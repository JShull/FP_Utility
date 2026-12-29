// Copyright (c) 2026 John B. Shull. See LICENSE.md.

namespace FuzzPhyte.Utility.Editor.Tests
{
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;

    public sealed class FPGrabDriveSerializationTests
    {
        [TestCase("linearDrive", 1200f, 120f, 1000f)]
        [TestCase("angularDrive", 800f, 80f, 500f)]
        public void InspectorRetainsCustomDriveValues(string field, float spring, float damper, float force)
        {
            var root = new GameObject("Drive serialization test");
            try
            {
                var motion = root.AddComponent<FP_ArticulationGrabMotion>();
                using var serialized = new SerializedObject(motion);
                var drive = serialized.FindProperty(field);
                Assert.That(drive, Is.Not.Null, field);
                Assert.That(drive.FindPropertyRelative("positionSpring").floatValue, Is.EqualTo(spring));
                Assert.That(drive.FindPropertyRelative("positionDamper").floatValue, Is.EqualTo(damper));
                Assert.That(drive.FindPropertyRelative("maximumForce").floatValue, Is.EqualTo(force));
                drive.FindPropertyRelative("positionSpring").floatValue = 345f;
                drive.FindPropertyRelative("useAcceleration").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var copy = Object.Instantiate(root, root.transform);
                using var restored = new SerializedObject(copy.GetComponent<FP_ArticulationGrabMotion>());
                var saved = restored.FindProperty(field);
                Assert.That(saved.FindPropertyRelative("positionSpring").floatValue, Is.EqualTo(345f));
                Assert.That(saved.FindPropertyRelative("useAcceleration").boolValue, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
