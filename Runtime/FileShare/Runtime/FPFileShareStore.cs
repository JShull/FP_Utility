// Copyright (c) 2026 John B. Shull
// FuzzPhyte LLC is a company associated with John B. Shull
// This file is part of FP_Utility Package.
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md and NOTICE.md.

namespace FuzzPhyte.Utility.FileShare
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A single-writer inbox for immutable files. The caller supplies a trusted local folder and
    /// a length-framed stream, owns the stream and disposes the store after the last operation.
    /// No HTTP, Editor, background thread or Unity API is required.
    /// </summary>
    public sealed class FPFileShareStore : IDisposable
    {
        private readonly string inbox;
        private readonly string staging;
        private readonly FileStream lease;
        private readonly long maximumBytes;
        private int busy;
        private bool disposed;

        public FPFileShareStore(string directory, long maximumBytes = FPFileShareProtocol.DefaultMaximumBytes)
        {
            if (maximumBytes < 1) throw new ArgumentOutOfRangeException(nameof(maximumBytes));
            this.maximumBytes = maximumBytes;
            inbox = Path.GetFullPath(directory);
            staging = Path.Combine(inbox, ".fp-fileshare-staging");
            Directory.CreateDirectory(inbox);
            RejectLinkedDirectories(inbox);
            Directory.CreateDirectory(staging);
            RejectLinkedDirectories(staging);
            string path = Path.Combine(staging, "receiver.lock");
            if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked inbox lock.");
            lease = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, System.IO.FileShare.None);
        }

        private static void RejectLinkedDirectories(string path)
        {
            for (var directory = new DirectoryInfo(path); directory != null; directory = directory.Parent)
                if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new ArgumentException("Choose an inbox without symbolic links or junctions.");
        }

        public string PathFor(Guid id, string name) =>
            Path.Combine(inbox, id.ToString("N") + "_" + FPFileShareProtocol.ValidateFileName(name));

        /// <summary>Reads exactly one declared frame. Returns only after a verified commit or a matching retry.</summary>
        public async Task<FPFileShareReceipt> ReceiveAsync(Stream source, Guid id, string name, long length,
            string sha256, CancellationToken cancellationToken = default, Action<long> progress = null)
        {
            if (disposed) throw new ObjectDisposedException(nameof(FPFileShareStore));
            if (source == null || !source.CanRead) throw new ArgumentException("Readable source required.");
            if (id == Guid.Empty || length < 0 || !FPFileShareProtocol.IsSha256(sha256))
                throw new ArgumentException("Invalid transfer descriptor.");
            if (length > maximumBytes) throw new FPFileShareException(FPFileShareFailure.SizeLimit, "File exceeds storage limit.");
            var destination = PathFor(id, name);
            string temporary = Path.Combine(staging, Guid.NewGuid().ToString("N") + ".part");
            if (Interlocked.Exchange(ref busy, 1) != 0) throw new InvalidOperationException("A transfer is in progress.");
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, System.IO.FileShare.None))
                {
                    var buffer = new byte[65536];
                    long count = 0;
                    while (count < length)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        int read = await source.ReadAsync(buffer, 0, (int)Math.Min(buffer.Length, length - count),
                            cancellationToken).ConfigureAwait(false);
                        if (read == 0) throw new EndOfStreamException("Upload ended before the declared length.");
                        await output.WriteAsync(buffer, 0, read, cancellationToken).ConfigureAwait(false);
                        count += read;
                        progress?.Invoke(count);
                    }
                    output.Flush(true);
                }
                cancellationToken.ThrowIfCancellationRequested();
                if (FPFileShareProtocol.HashFile(temporary, cancellationToken) != sha256)
                    throw new FPFileShareException(FPFileShareFailure.ChecksumMismatch, "Rejected upload: checksum mismatch.");

                var prior = Directory.GetFiles(inbox, id.ToString("N") + "_*");
                bool duplicate = prior.Length != 0;
                if (duplicate && (prior.Length != 1 || !string.Equals(Path.GetFileName(prior[0]), Path.GetFileName(destination), StringComparison.Ordinal)
                    || (File.GetAttributes(prior[0]) & FileAttributes.ReparsePoint) != 0
                    || new FileInfo(prior[0]).Length != length || FPFileShareProtocol.HashFile(prior[0], cancellationToken) != sha256))
                    throw new FPFileShareException(FPFileShareFailure.Conflict, "Rejected upload: transfer ID already belongs to a different file.");
                cancellationToken.ThrowIfCancellationRequested();
                if (!duplicate) File.Move(temporary, destination);
                return new FPFileShareReceipt(id, name, length, sha256, duplicate);
            }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                finally { Interlocked.Exchange(ref busy, 0); }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            lease.Dispose();
        }
    }
}
