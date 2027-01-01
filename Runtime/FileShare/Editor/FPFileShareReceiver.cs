// Copyright (c) 2026 John B. Shull. FuzzPhyte LLC.
// Public license: GNU GPLv3-or-later. See LICENSE.md.
namespace FuzzPhyte.Utility.FileShare.Editor
{
    using System;
    using System.Collections.Concurrent;
    using System.Globalization;
    using System.IO;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;

    public sealed class FPFileShareReceivedFile
    {
        public FPFileShareReceipt Receipt { get; }
        public string Path { get; }
        public FPFileShareReceivedFile(FPFileShareReceipt receipt, string path) { Receipt = receipt; Path = path; }
    }

    /// <summary>Single-request-at-a-time receiver. No Unity API is used on its worker thread.</summary>
    public sealed class FPFileShareReceiver : IDisposable
    {
        private readonly HttpListener listener = new HttpListener();
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly ConcurrentQueue<FPFileShareReceivedFile> received = new ConcurrentQueue<FPFileShareReceivedFile>();
        private readonly FPFileShareStore store;
        private readonly long maximumBytes;
        private readonly int requestTimeoutSeconds;
        private volatile string status = "Listening";
        private int disposed;

        public string Endpoint { get; }
        public string PairingToken { get; }
        public string Status => status;
        public Task Completion { get; }
        public bool IsRunning => !Completion.IsCompleted && !stop.IsCancellationRequested;
        public bool TryDequeue(out FPFileShareReceivedFile file) => received.TryDequeue(out file);

        public FPFileShareReceiver(string address, int port, string inboxPath,
            long maximumBytes = FPFileShareProtocol.DefaultMaximumBytes, int requestTimeoutSeconds = 120)
        {
            if (!IPAddress.TryParse(address, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork
                || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.Broadcast))
                throw new ArgumentException("Choose one explicit IPv4 interface address.");
            if (port < 1024 || port > 65535) throw new ArgumentOutOfRangeException(nameof(port));
            if (maximumBytes < 1) throw new ArgumentOutOfRangeException(nameof(maximumBytes));
            if (requestTimeoutSeconds < 1) throw new ArgumentOutOfRangeException(nameof(requestTimeoutSeconds));
            this.maximumBytes = maximumBytes;
            this.requestTimeoutSeconds = requestTimeoutSeconds;
            Endpoint = $"http://{ip}:{port}/";
            PairingToken = FPFileShareProtocol.CreateToken();
            try
            {
                store = new FPFileShareStore(inboxPath, maximumBytes);
                listener.Prefixes.Add(Endpoint);
                listener.Start();
                Completion = Task.Run(RunAsync);
            }
            catch
            {
                listener.Close();
                store?.Dispose();
                stop.Dispose();
                throw;
            }
        }

        private async Task RunAsync()
        {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    var context = await listener.GetContextAsync().ConfigureAwait(false);
                    await ReceiveAsync(context).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                status = stop.IsCancellationRequested ? "Stopped" : "Receiver stopped: " + ex.Message;
            }
            finally
            {
                listener.Close();
                store.Dispose();
            }
        }

        private async Task ReceiveAsync(HttpListenerContext context)
        {
            var request = context.Request;
            var response = context.Response;
            response.KeepAlive = false;
            response.ContentLength64 = 0;
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(requestTimeoutSeconds));
                // Closing the stream also interrupts Mono implementations that ignore ReadAsync cancellation.
                using (timeout.Token.Register(() => { try { request.InputStream.Close(); response.Abort(); } catch { } }))
                try
                {
                    if (FPFileShareProtocol.NormalizeToken(request.Headers[FPFileShareProtocol.TokenHeader]) != PairingToken)
                    {
                        // Bound online guessing; requests are processed sequentially by this receiver.
                        await Task.Delay(250, timeout.Token).ConfigureAwait(false);
                        response.StatusCode = 401;
                        return;
                    }
                    if (request.HttpMethod != "POST" || !string.IsNullOrEmpty(request.Url.Query)
                        || !request.Url.AbsolutePath.StartsWith(FPFileShareProtocol.Route, StringComparison.Ordinal)
                        || !Guid.TryParseExact(request.Url.AbsolutePath.Substring(FPFileShareProtocol.Route.Length), "N", out var id)
                        || id == Guid.Empty)
                    { response.StatusCode = 400; return; }
                    if (request.ContentLength64 < 0) { response.StatusCode = 411; return; }
                    if (request.ContentLength64 > maximumBytes) { response.StatusCode = 413; return; }
                    string hash = request.Headers[FPFileShareProtocol.HashHeader];
                    if (!FPFileShareProtocol.IsSha256(hash)) { response.StatusCode = 400; return; }
                    string name;
                    try { name = FPFileShareProtocol.DecodeFileName(request.Headers[FPFileShareProtocol.NameHeader]); }
                    catch (Exception ex) when (ex is ArgumentException || ex is FormatException)
                    {
                        // Closing a socket with unread data can reset it before the sender receives HTTP 400.
                        // Drain only a small, authenticated frame within the existing request deadline.
                        if (request.ContentLength64 > 0 && request.ContentLength64 <= 4096)
                        {
                            var discard = new byte[(int)request.ContentLength64];
                            int remaining = discard.Length;
                            while (remaining > 0)
                            {
                                int read = await request.InputStream.ReadAsync(discard, 0, remaining, timeout.Token).ConfigureAwait(false);
                                if (read == 0) break;
                                remaining -= read;
                            }
                        }
                        response.StatusCode = 400;
                        return;
                    }

                    long count = request.ContentLength64;
                    var receipt = await store.ReceiveAsync(request.InputStream, id, name, count, hash, timeout.Token,
                        bytes => status = $"Receiving {name}: {bytes:N0} / {count:N0} bytes").ConfigureAwait(false);
                    string destination = store.PathFor(id, name);
                    bool duplicate = receipt.AlreadyReceived;
                    response.StatusCode = duplicate ? 200 : 201;
                    response.Headers[FPFileShareProtocol.IdHeader] = id.ToString("N");
                    response.Headers[FPFileShareProtocol.NameHeader] = FPFileShareProtocol.EncodeFileName(name);
                    response.Headers[FPFileShareProtocol.HashHeader] = hash;
                    response.Headers[FPFileShareProtocol.LengthHeader] = count.ToString(CultureInfo.InvariantCulture);
                    received.Enqueue(new FPFileShareReceivedFile(receipt, destination));
                    // Bound retained notifications when the UI is not polling.
                    while (received.Count > 100) received.TryDequeue(out _);
                    status = duplicate ? $"Already received: {name}" : $"Saved: {name}";
                }
                catch (FPFileShareException ex) when (ex.Failure == FPFileShareFailure.ChecksumMismatch ||
                    ex.Failure == FPFileShareFailure.Conflict)
                {
                    status = ex.Message;
                    response.StatusCode = ex.Failure == FPFileShareFailure.Conflict ? 409 : 422;
                }
                catch (Exception ex)
                {
                    status = timeout.IsCancellationRequested ? "Upload cancelled or timed out." : "Upload failed: " + ex.Message;
                    try { response.StatusCode = 500; } catch { }
                }
                finally
                {
                    try { response.Close(); } catch { }
                }
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            stop.Cancel();
            listener.Close();
            // Worker continuations do not use Unity's synchronization context.
            if (Completion.Wait(TimeSpan.FromSeconds(2))) stop.Dispose();
            status = "Stopped";
        }
    }
}
