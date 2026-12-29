// Copyright (c) 2026 John B. Shull. See LICENSE.md.
#ifndef FP_DITHER_LIGHTING_INPUT_INCLUDED
#define FP_DITHER_LIGHTING_INPUT_INCLUDED
// Supply our material layout to the stock URP pass implementations.
#define UNIVERSAL_LIT_INPUT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/NormalMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/DetailMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/ParallaxMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitFeatures.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/SurfaceType.hlsl"

// Identical in every pass: do not put material members behind keywords.
CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _BaseMap_TexelSize;
half4 _BaseColor;
half _Metallic, _Smoothness, _BumpScale, _Cutoff;
float _DitherStrength, _DitherScale, _DitherColorSteps, _DitherAmount;
float _DitherBias, _DitherMaskStrength, _DitherPattern, _DitherRotation;
float _DitherArmRatio, _DitherFiltering;
float _LightingDitherStrength, _ShadowDitherStrength, _LightingSteps, _ShadowSteps;
UNITY_TEXTURE_STREAMING_DEBUG_VARS;
CBUFFER_END

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
UNITY_TEXTURE_STREAMING_DEBUG_VARS_FOR_TEX(_BaseMap);
TEXTURE2D(_DitherStamp);
// Explicit point/repeat and LOD zero preserve calibrated ranks. Distance fade
// handles minification; averaged rank mipmaps would bias the tone distribution.
SAMPLER(sampler_FP_Stamp_point_repeat);

// Shared by the forward, depth, shadow and motion-vector passes.
half4 SampleBaseMap(float2 uv) { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv); }
half4 SampleBumpMap(float2 uv) { return SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv); }
half4 GetBaseColor() { return _BaseColor; }
half GetCutoff() { return _Cutoff; }
half GetBumpScale() { return _BumpScale; }
half GetMetallic() { return _Metallic; }
half GetSmoothness() { return _Smoothness; }

// This material has scalar metallic/smoothness and no specular or detail maps.
static const half4 _SpecColor = half4(0, 0, 0, 1);
half4 GetSpecColor() { return _SpecColor; }
half4 SampleMetallicGlossMap(float2 uv) { return half4(_Metallic.xxx, 1); }
half4 SampleSpecGlossMap(float2 uv) { return _SpecColor; }
half4 SampleDetailMask(float2 uv) { return 0; }
float4 GetDetailAlbedoMapST() { return float4(1, 1, 0, 0); }

void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData surface)
{
    surface = (SurfaceData)0;
    half4 base = SampleBaseMap(uv) * GetBaseColor();
    surface.alpha = AlphaDiscard(base.a, GetCutoff());
    surface.albedo = base.rgb;
    surface.metallic = _Metallic;
    surface.smoothness = _Smoothness;
    surface.normalTS = SampleNormal(uv);
    surface.occlusion = 1;
}
#endif
