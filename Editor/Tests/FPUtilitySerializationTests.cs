// Copyright (c) 2026 John B. Shull. See LICENSE.md.

namespace FuzzPhyte.Utility.Editor.Tests
{
    using System.Collections.Generic;
    using System.Runtime.Serialization;
    using NUnit.Framework;

    public sealed class FPUtilitySerializationTests
    {
        [Test]
        public void TypedCollectionsRoundTripAsXml()
        {
            var values = new Dictionary<string, int[]> { ["café"] = new[] { 2, 7 } };
            var bytes = FP_SerilizeDeserialize.Serialize(values);
            Assert.That(bytes[0], Is.EqualTo((byte)'<'));
            var copy = FP_SerilizeDeserialize.Deserialize<Dictionary<string, int[]>>(bytes);
            Assert.That(copy["café"], Is.EqualTo(values["café"]));
        }

        [Test]
        public void MissingPayloadReturnsDefault()
        {
            Assert.That(FP_SerilizeDeserialize.Deserialize<string>(null), Is.Null);
            Assert.That(FP_SerilizeDeserialize.Deserialize<int>(System.Array.Empty<byte>()), Is.Zero);
        }

        [Test]
        public void WrongContractIsRejected()
        {
            var bytes = FP_SerilizeDeserialize.Serialize("12");
            Assert.Throws<SerializationException>(() => FP_SerilizeDeserialize.Deserialize<int>(bytes));
        }

        [Test]
        public void InvalidBinaryPayloadIsRejected()
        {
            Assert.That(() => FP_SerilizeDeserialize.Deserialize<string>(new byte[] { 0, 1, 0, 0, 255 }),
                Throws.InstanceOf<SerializationException>().Or.InstanceOf<System.Xml.XmlException>());
        }
    }
}
