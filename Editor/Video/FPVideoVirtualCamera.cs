// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    internal enum FPVideoTarget { Generic, Meshroom, RealityCaptureRealityScan, ITwinCapture, ArcGISDrone2Map, Cesium, GaussianSplatting }
    internal enum FPVideoImageFormat { JPEG, PNG }

    [Serializable]
    internal sealed class FPVideoImageOptions
    {
        public FPVideoTarget target;
        public FPVideoImageFormat format;
        public int interval = 10, first, quality = 98;
        public bool images = true, exif = true, csv = true, json = true, intrinsics = true, poses = true, allViews;
        public List<FPVideoVirtualCamera> views = new List<FPVideoVirtualCamera>();
    }

    [Serializable]
    internal sealed class FPVideoVirtualCamera
    {
        public string name;
        public FPVideoLensMode lensMode;
        public FPVideoProjection projection;
        public Vector3 rotation;
        public int width, height;
        public float horizontalFov, verticalFov;
        public double fx, fy, cx, cy;

        internal static Quaternion Home(FPVideoUnwrapSettings s, FPVideoLensMode lens)
        {
            if (lens == FPVideoLensMode.Composite) return Quaternion.identity;
            bool b = lens == FPVideoLensMode.CameraB;
            if (s.useFactoryCalibration && s.factoryCalibration != null)
                return s.factoryCalibration.WorldToLens(b ? 1 : 0).transpose.rotation;
            return Quaternion.Euler(b ? s.rightRotation : s.leftRotation);
        }
        internal static Quaternion Correction(FPVideoUnwrapSettings s, FPVideoImuMotion motion, double seconds)
            => s.stabilizeMotion ? (motion ?? throw new InvalidOperationException("Load IMU motion before enabling stabilization.")).Correction(seconds, s) : Quaternion.identity;

        internal static Quaternion View(FPVideoUnwrapSettings s, FPVideoImuMotion motion, double seconds)
        {
            return Correction(s, motion, seconds) * Home(s, s.lensMode) * Quaternion.Euler(s.rotation);
        }
        internal static FPVideoVirtualCamera Capture(string name, FPVideoUnwrapSettings s)
        {
            bool perspective = s.projection == FPVideoProjection.Perspective;
            double focal = perspective ? s.width / (2 * Math.Tan(s.horizontalFov * Math.PI / 360)) : 0;
            float h = s.projection == FPVideoProjection.Equirectangular || s.projection == FPVideoProjection.Cylindrical ? 360 : s.horizontalFov;
            float v = perspective ? (float)(Math.Atan(s.height / (2 * focal)) * 360 / Math.PI) :
                s.projection == FPVideoProjection.Cylindrical ? s.verticalFov : h * s.height / s.width;
            return new FPVideoVirtualCamera
            {
                name = name, lensMode = s.lensMode,
                projection = s.projection,
                rotation = s.rotation,
                width = s.width,
                height = s.height,
                horizontalFov = h,
                verticalFov = v,
                fx = focal,
                fy = focal,
                cx = s.width * .5,
                cy = s.height * .5
            };
        }
        internal void Apply(FPVideoUnwrapSettings s)
        {
            s.lensMode = lensMode; s.projection = projection; s.rotation = rotation; s.width = width; s.height = height;
            if (horizontalFov < 179) s.horizontalFov = horizontalFov;
            if (projection == FPVideoProjection.Cylindrical) s.verticalFov = verticalFov;
        }

        internal static List<FPVideoVirtualCamera> Expand(List<FPVideoVirtualCamera> selected, FPVideoUnwrapSettings current)
        {
            var result = new List<FPVideoVirtualCamera>();
            foreach (var view in selected)
            {
                if (view.lensMode != FPVideoLensMode.Both) { result.Add(view); continue; }
                var pair = current.Snapshot();
                view.Apply(pair);
                for (int k = 0; k < 2; k++)
                {
                    pair.lensMode = FPVideoLensFraming.Select(view.lensMode, k);
                    result.Add(Capture(view.name + (k == 0 ? " A" : " B"), pair));
                }
            }
            return result;
        }

        internal static Vector3 Ray(FPVideoUnwrapSettings s, float x, float y)
        {
            float h = s.horizontalFov * Mathf.Deg2Rad * .5f, aspect = (float)s.width / s.height;
            if (s.projection == FPVideoProjection.Perspective) return new Vector3(x * Mathf.Tan(h), y * Mathf.Tan(h) / aspect, 1).normalized;
            bool crop = s.projection == FPVideoProjection.EquirectangularCrop;
            float lon = x * (crop ? h : Mathf.PI), lat = y * (crop ? h / aspect : Mathf.PI * .5f);
            if (s.projection == FPVideoProjection.Cylindrical)
                return new Vector3(Mathf.Sin(lon), y * Mathf.Tan(s.verticalFov * Mathf.Deg2Rad * .5f), Mathf.Cos(lon)).normalized;
            return new Vector3(Mathf.Sin(lon) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Cos(lon) * Mathf.Cos(lat));
        }
        internal static Vector3 Boundary(FPVideoUnwrapSettings s, int point)
        {
            float t = (point % 32) / 16f - 1;
            switch ((point / 32) % 4)
            {
                case 0: return Ray(s, t, 1);
                case 1: return Ray(s, 1, -t);
                case 2: return Ray(s, -t, -1);
                default: return Ray(s, -1, t);
            }
        }
    }
}
