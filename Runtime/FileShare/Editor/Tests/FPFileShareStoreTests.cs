// Copyright (c) 2026 John B. Shull
// FuzzPhyte LLC is a company associated with John B. Shull
// This file is part of FP_Utility Package.
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md and NOTICE.md.

namespace FuzzPhyte.Utility.FileShare.Editor.Tests
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using NUnit.Framework;

    public sealed class FPFileShareStoreTests
    {
        private string root;
        private Guid id;
        private byte[] bytes;
        private string digest;

        [SetUp]
        public void Prepare()
        {
            id = Guid.NewGuid();
            root = Path.Combine(Path.GetTempPath(), "FPStore-" + id.ToString("N"));
            Directory.CreateDirectory(root);
            bytes = new byte[140711];
            new Random(8).NextBytes(bytes);
            string file = Path.Combine(root, "fixture");
            File.WriteAllBytes(file, bytes);
            digest = FPFileShareProtocol.HashFile(file);
            File.Delete(file);
        }

        [TearDown]
        public void Cleanup() => Directory.Delete(root, true);

        [Test]
        public async Task FramedReadDoesNotConsumeNextMessageAndRetrySurvivesRestart()
        {
            using var source = new MemoryStream();
            source.Write(bytes, 0, bytes.Length);
            source.WriteByte(73);
            source.Position = 0;
            using (var store = new FPFileShareStore(root))
            {
                var receipt = await store.ReceiveAsync(source, id, "data", bytes.Length, digest);
                Assert.IsFalse(receipt.AlreadyReceived);
                Assert.AreEqual(73, source.ReadByte());
                CollectionAssert.AreEqual(bytes, File.ReadAllBytes(store.PathFor(id, "data")));
            }
            using var reopened = new FPFileShareStore(root);
            source.Position = 0;
            Assert.IsTrue((await reopened.ReceiveAsync(source, id, "data", bytes.Length, digest)).AlreadyReceived);
            Assert.AreEqual(1, Directory.GetFiles(root).Length);
        }

        [Test]
        public async Task FailureLeavesNoPartialOrCommittedFiles()
        {
            using var store = new FPFileShareStore(root, bytes.Length);
            using var cancelled = new CancellationTokenSource();
            await Reject<EndOfStreamException>(store.ReceiveAsync(Stream.Null, id, "x", bytes.Length, digest));
            await Reject<FPFileShareException>(store.ReceiveAsync(Stream.Null, id, "x", bytes.Length + 1, digest));
            await Reject<ArgumentException>(store.ReceiveAsync(Stream.Null, id, "../x", 0, digest));
            await Reject<OperationCanceledException>(store.ReceiveAsync(new MemoryStream(bytes), id, "x", bytes.Length,
                digest, cancelled.Token, _ => cancelled.Cancel()));
            Assert.IsEmpty(Directory.GetFiles(root));
            Assert.IsEmpty(Directory.GetFiles(root, "*.part", SearchOption.AllDirectories));
        }

        private static async Task Reject<T>(Task operation) where T : Exception
        {
            try { await operation; }
            catch (T) { return; }
            Assert.Fail("Expected " + typeof(T).Name);
        }
    }
}
