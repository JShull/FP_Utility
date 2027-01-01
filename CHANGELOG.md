# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

- Added FPFileMetadata for iOS UTC modification times and lengths with FileInfo fallback.

- Add FPDeviceClock with native iOS and Android offset lookup, managed fallback and a minute cache. FP_ClassicClock reads one consistent time per frame.

- Add FPStageTimer for bounded elapsed and per-stage timings in the Editor and players.
- Limit FPMemoryDebug recorders and memory logging to the Editor.

- Add synchronized layered music, milestone presets, intensity curves, section sequencing, stingers and independent dialogue and listening controls alongside the original track player.
- Add Music Composer for aligned WAV loop baking, waveform and mix previews, milestone editing and a local Suno MCP handoff through Codex.
- Add the FP Music Example and TellVR Music samples.

## [1.3.1] - 2026-12-31

- Extract `FPFileShareStore` for verified runtime stream storage and retry receipts. The Editor inbox uses the same store with its existing v1 HTTP contract.
- Drain small authenticated uploads with invalid file names before returning HTTP 400 to avoid connection resets.

## [1.3.0] - 2026-12-29

- Add Editor CLI preview and WAV export for the Segment and Combine tools, with trim, mute, cut, placement, gain, fades and clipping control.
- Fix the processed Segment export counting crossfade overlap twice and leaving trailing silence.
- Support both direct and nested Unity Pipeline responses in the ElevenLabs PowerShell wrapper. Preserve the existing approval and resume checks.

## [1.2.1] - 2026-12-28

### Fixed

- Update `FP_DitherLightingLit` for URP 17.7. The shader forwards the current
  lighting arguments, owns its texture samplers and uses the new motion-vector pass.
- Add Direct3D and Android Vulkan compilation checks for all six passes, including
  stereo forward lighting and alpha-tested motion vectors.

## [1.2.0] - 2026-12-28

- Require Unity 6000.7.0f1 and align Shader Graph, Timeline and Entities with
  the 6.7 project. Use the FPDebugHelp assembly lookup pattern in SVG and mesh tests.
- Replace BinaryFormatter with typed XML in `FP_SerilizeDeserialize`. The byte
  format has changed. Migrate existing binary data before upgrading.
- Expose persistent linear and angular drive settings for compliant grabs.
- Apply the startup snap to the grip hierarchy before computing the joint anchors.
- Log normal timer completion only when `FP_VERBOSE_DIAGNOSTICS` is defined.

- Add Mesh Surface Painter with target locking, Smart Fill and Triangle brushes,
  selection and masking strokes, active tool icons and stroke undo. Apply one
  material across selected surfaces with optional planar UVs on a new mesh asset.

- Add independent Camera A, Camera B and synchronized Both previews to FP Video
  Unwrap with lens-relative rotation, horizontal FOV zoom, hemisphere coverage,
  frame and range fitting, paired MP4/EXR exports and per-view GPS poses.

- Add optional BlueBoat DataFlash ingestion, camera and boat IMU alignment,
  drift estimation, WGS84 frame tables, reusable recording projects and an
  Edit Mode trajectory and camera proxy to FP Video Unwrap.
- Add panorama framing, spherical crops, named virtual cameras, geotagged
  JPEG and PNG sequence workflows, reconstruction sidecars and optional timed
  MP4 GPS metadata. No new package or runtime dependency.
- Verify encoded EXR pixel values directly in the precision regression test
  so Gamma project texture import conversion does not change the measurement.

## [1.1.2] - 2026-11-17

Lots of fixes and updates to 360 viewer and Insta 360 support

### [1.1.2] Added

- [@JShull](https://github.com/jshull)
  - Add opt-in Unity-native X6 IMU synchronization, Burst/double-precision quaternion fusion, gravity-gated horizon leveling, source-time forward/back motion smoothing and relative direction lock. Read only the indexed IMU trailer; share deterministic poses between preview, MP4 and EXR, with method/timing provenance. Require supported factory projection and reversed tracks. Absolute heading, vendor FlowState equivalence and rolling-shutter correction remain unqualified.
  - Add opt-in GPU texture preview through public Unity VideoPlayer APIs with Edit Mode player-loop pumping, matched lens frames, serial asynchronous seeks, stable paused frames and GPU-only atlas composition. Retain CPU preview fallback and the existing exact export decoder. Qualify full-resolution paired HEVC playback in an isolated project before integration and add GPU seek/scaling regression tests. Hardware-decoder selection remains platform-dependent.
  - Fix progressive GPU preview latency under Editor load by allowing frame drops only during playback, restoring exact delivery for scrub seeks. Verify a 35-second paired-HEVC stress run and forward/reverse pixel-accurate scrubbing after playback; export timing is unchanged.
  - Add a persistent direct Output MP4 path to Video Unwrap so export works when native Save dialogs are unavailable, including automated Editor sessions. Report empty dialog results in-window and retain overwrite protection.
  - Add FP16 linear stitching/grading storage with an explicit SDR preview/MP4 resolve, precision status/provenance, and full-source-resolution half-float EXR frame export with direct output paths and overwrite protection. Validate a high-precision ramp through processing and EXR roundtrip. Document that tested native video decoders still quantize Main10 input to about 8-bit precision; end-to-end 10-bit video remains blocked, with no new native dependencies.
  - Add bounded managed X6 metadata/protobuf inspection and opt-in factory offset_v6 lens projection, using measured unified-sphere intrinsics, 13 distortion terms, rotations and explicit track binding across diagnostics, flow, preview and exports. Preserve manual calibration for comparison; add calibration JSON v4 and legacy migration. Validate CPU/reference and GPU/CPU projection plus malformed metadata rejection. Translation and rolling-shutter correction remain unapplied.
  - Add Vivid, Shadow detail and Vivid + shadow detail creative curves, with muted-color vibrance, luminance-targeted shadow lift, highlight/black preservation and coherent SDR gamut fitting. Extend ramp/reference, chroma and diagnostic-isolation tests.
  - Add Neutral, Soft film, Flat Log113 (creative) and Custom gamma output curves with adjustable strength, exact sRGB toe handling, reset/bypass and export method provenance. Curve looks are separate from manufacturer input-profile conversion.
  - Add 1024/2048/4096/full-source preview detail with parallel Burst CPU resizing before reduced GPU upload for high-resolution INSV. Reuse the installed Burst package, keep export decoding at source resolution and display actual preview dimensions. Verify spatial scaling rather than native cropping. Undocumented native playback probes remain outside the package.
  - Support paired-track INSV through managed temporary MP4 track views and synchronized Unity-native lens decoding. Combine decoded lenses on the GPU without CPU image stitching; validate matching track geometry/timing and retain first-track audio. Add INSV drag/drop, per-lens dimensions and staging/decode tests. High-bit-depth inputs currently pass through the existing 8-bit SDR output pipeline.
  - Add optional GPU temporal smoothing for Video Unwrap seam vectors with confidence, appearance, displacement and photometric rejection. Share source-timestamp filtering across preview/export; reset on seeks, skipped/reversed frames and calibration changes, and keep paused repaints stable. Add response/motion-reset controls, calibration JSON v3 with legacy migration, export provenance and temporal regression tests.
  - Add opt-in Unity compute-shader Farnebäck seam correspondence with bidirectional confidence, bounded lens-B warp, ordinary-blend rejection fallback and vector/confidence/warped-difference previews. Reuse GPU textures without production readback or new dependencies. Add calibration JSON v2 with v1 migration, method provenance and synthetic GPU/reprojection regression tests.
  - Add Video Unwrap lens A/B, overlap overlay, difference and coverage previews, pointer-centered image zoom/pan and alignment grid. Add independent lens B mapping, opt-in directional seam yaw/width and validated calibration-only JSON save/load with Undo. Diagnostic views remain preview-only; legacy blending stays the default.
  - Add FP Video Unwrap: native Editor decoding of staged MP4-container LRV files, configurable dual-fisheye stitching, equirectangular/cylindrical/perspective previews and MP4 exports. Reuse Audio Combine's timeline ruler/playhead with scrubbing, zoom/pan, export bookends and source/output panels. Include first-track audio trimming, SHA-256/provenance reports, cancellation and overwrite protection. The internal Unity decoder is version-checked; lens calibration and manufacturer stabilization remain explicit limitations.
  - Add Scene Reference Replacer missing-type/path diagnostics, blocked-only filtering, reviewed type/callback-compatible candidate suggestions, and a separate Keep Objects preservation preview/apply workflow. Explicit subtree moves retain references, use Undo and stale preflight, report dependencies back to the retiring hierarchy, and block unsupported prefab/activation changes. No scene migration is performed automatically.

### [1.1.2] Fixes

- [@JShull](https://github.com/jshull)
  - Recover Video Unwrap GPU preview timeouts by releasing the GPU players and switching to CPU preview at the current playhead. Include requested and received lens frame indices in seek timeout diagnostics.
  - Fix Video Unwrap Browse throwing on an empty or malformed File path. Use an existing source folder when available and otherwise let the file picker choose its default directory.
  - Fix Scene Reference Replacer previews becoming stale after unrelated Editor object notifications: coalesce notifications and compare live scene snapshots before disabling Apply. Actual scene changes and project imports still invalidate previews, and apply retains full preflight validation.
  - Replace the blanket PlayableDirector coverage warning with a read-only audit of exposed fields and playable/Timeline track/clip asset references, per-Director resolution, old-hierarchy counts, concrete locations, Select/Ping controls and Markdown report entries. Custom nested asset graphs and orphan table entries remain explicitly outside coverage; no new replacement writes are enabled.
  - Avoid decoding audio from the recording start for late trims: qualified Windows Unity 6000.6 / 48 kHz sources use sample-time native seeking with a five-second preroll and measured one-sample offset compensation. Keep sequential trimming as a fallback, display preparation progress, record audio trim provenance and compare PCM/output counts against the sequential baseline.
  - List audio tracks and export their channels to separate full-source mono WAV files. Allow variable-timing paired INSV preview and export of a single matching one-frame timing gap by repeating the preceding frame.
  - Import an external companion WAV with a synchronized waveform lane, timing offset and independent linear gains for mixing with video audio on export.
  - Allow the experimental GPU preview to map a single matching one-frame lens timing gap onto the source timeline.
  - Dispose live GPU preview players before Unity reloads scripts or exits, avoiding orphaned native decoder instances.
  - Capture each ready VideoPlayer frame into a separate GPU lens texture before publishing matching lens frames.
  - Drain queued audio at end of stream and pad a short embedded-audio tail with silence while retaining companion audio, recording the padding in the export report.
  - Add exploratory three-frame lens-boundary and factory-projection overlap analysis with a safety margin and spherical coverage map.
  - Add opt-in GPU output color tuning for Video Unwrap: exposure, contrast, saturation, relative temperature/tint, bypass and neutral reset with Undo. Apply the same grade to Composite preview and export while preserving ungraded stitching diagnostics and flow inputs. Record the controls in export settings; lens-only profiles preserve the current grade. The pipeline remains SDR without automatic camera Log/HDR conversion.
  - Preserve the ordinary feathered seam blend when GPU flow rejects a correspondence, instead of switching to a hard dominant-lens cut. Add a regression check against flow-off output in untextured overlap.
  - Raise Video Unwrap's maximum seam-warp setting from 5° to 10° in the UI and validation.
  - Fix progressive Video Unwrap export smearing with explicit H.264 High profile, one-second GOPs and a configurable 40 Mbps default target. Show bitrate size budget, export fps and estimated remaining time. Batch frames within a bounded Editor update budget, throttle export repaints and avoid redundant GPU uploads of CPU encoding pixels.
  - Smooth Video Unwrap playback by separating sequential frame decoding from throttled drag scrubbing, reusing cached frame objects and advancing the playhead from a wall clock. Show decode timing in the preview status and cover playback/seek/scrub transitions with regression tests.
  - Harden Scene Reference Replacer phases 2–3: block colliding destination selections, unverified empty destination types, changed collection layouts and outgoing bindings across different playable assets. Revalidate selected destinations during/after apply to catch callback changes and roll back. Already-matching outgoing selections skip without dirtying the scene or adding Undo history. Expand focused acceptance tests.
  - Extend Scene Reference Replacer with hierarchy inventory and boundary tracing, unique/manual mappings, per-edit previews, event/Timeline compatibility checks, atomic preflight and Undo rollback, prefab overrides, opt-in outgoing field/collection-slot transfers, post-apply audits and Markdown reports. Preserve object-pair mode. Event-list migration and exposed-reference tables remain manual; see `Editor/FPSceneReferenceReplacer.md`.
  - Share Audio Combine's ruler, time mapping and playhead rendering with Motion Studio through an internal Editor helper. Audio editing and playback behavior are preserved; no public API or package dependency was added.

## [1.1.1] - 2026-10-26

Lots of fixes and minor tweaks to existing motion based work, adjustments to blendshape renaming from the editor, and some Android APK launching ability

- [@JShull](https://github.com/jshull)
  - Add the optional **Android App Launcher** UPM sample, isolated from core assemblies. Launch installed applications by package identifier with structured results, versioned string/JSON handoff, a UnityEvent binder, examples, and sample-local Edit Mode tests.
  - Document explicit manifest package visibility configuration, receiving Activity lifecycle limitations, and two-APK device validation. No manifest, native plugin, or dependency is installed automatically.
  - Keep development on the existing `1.1.0` branch; retain the older version on `main`.
  - Refresh New Hierarchy header visuals after hierarchy changes and scene transitions without requiring a Legacy Hierarchy toggle.
  - Add **FuzzPhyte > Utility > Animation > Binding Rename** for selecting and renaming one animated property, including blendshape names. Support Undo-backed standalone `.anim` edits and separate copies for imported clips; preserve curve data, binding paths/types, events and settings, with collision validation and Editor regressions.
  - Extend BlendShape Rename's preview with FBX renderer/material-slot discovery, all-slot or individual-slot overrides, original-material restoration, Undo and reset controls. Keep material choices preview-only and retain matching overrides across reloads.
  - Add **FuzzPhyte > Utility > Mesh > BlendShape Rename** with independently selectable rename rows, a whole-model shaded preview/material override using the shared mesh preview controls, and separate FBX-copy output. Preserve binary/ASCII FBX content and importer settings without adding an exporter dependency; validate names, stale sources, collisions and output paths, with Edit Mode regressions.
  - Add opt-in positive-Z facing for `FP_LookAtLockAxis` so forward-facing characters can look at marker locations while preserving legacy negative-Z defaults.
  - Add `FP_LookAtLockAxis` Target Position / Target Direction Inspector modes, defaulting existing components to position tracking, with mode-specific gizmos and regression coverage.
  - Fix `FP_LookAtLockAxis` full-circle tracking with starting-pose axis constraints, all axis combinations, Z-only up-axis pointing, undefined-direction guards, and safe setup fallback. Replace world Euler masking; add rotation regressions and document the changed tilted-object behavior.
  - Store the shared Alt-click icon palette and saved-scene header style selections in the host project's `ProjectSettings/FPHeaderSettings.json`, with legacy preference migration and GUID-based scene/style references.
  - Preserve and report missing references during palette edits; add legacy recovery and merge-based JSON transfer with companion Unity asset packages and optional saved-scene export.
  - Save new header style assets under `Assets/_FPUtility/HeaderStyles` outside the updatable package. Document version control, original metadata recovery, and transfer workflows.

### [1.1.1] Added

- [@JShull](https://github.com/jshull)
  - Shared preview pan and world-units-per-pixel calculations between the Mesh Vertex Painter and vegetation rig editor, with perspective/orthographic projection tests.
  - Added separate opaque/cutout PolySpatial surface candidates with seven procedural albedo patterns expressed in the documented MaterialX Custom Function subset, a desktop comparison and 12 additional regressions (176/176 package tests passed). Native lighting/shadows remain conventional. PolySpatial export, visionOS builds and headset performance are explicitly pending; no platform dependency was added.
  - Added the first custom-stamp slice to `FP_DitherLightingLit`: a calibrated lightning-bolt rank texture, shared sampling for albedo/light/shadow styling, standalone comparison scene, reproducible offline polygon-to-rank helper and GPU/render regressions. Added a sourced Vision Pro/Meta XR support matrix that separates Unity/Metal from PolySpatial/RealityKit and tracks remaining device acceptance.
  - Added opt-in `FP_DitherLightingLit` material lighting with independent albedo, direct diffuse and received-shadow strengths, shared analytic patterns, ordinary alpha cutout and URP pass integration. Added a mixed standard/stylized lighting example and render regression tests. Existing albedo Shader Graphs and project renderer settings are preserved; device profiling and orthographic screen-space-shadow validation remain pending.
  - Expanded FP Dither with analytic square, dot, line, plus, diamond and five-point star patterns, a material dropdown, rotation, plus arm ratio, and derivative-based edge/minification filtering. Preserved Bayer defaults and existing property/subgraph IDs. Added a seven-pattern comparison scene, GPU tone/coverage/repetition regressions and a reproducible offline star-area helper. Headset performance remains pending; custom stamps are supplied separately on the lighting shader.
  - Added `FP_Dither` URP Lit character/organic Shader Graphs and a texture-cutout foliage variant with a shared UV-space Bayer 4x4 core, independent quantization/dither controls, synthetic comparison materials/scene, and eleven Edit Mode/GPU contract checks. All 124 package Editor tests passed; a supplied tree rendered across four LODs with preserved cutouts and shadows. Representative character and headset validation/performance remain pending. See `Runtime/Design/FP_Dither/README.md`.
  - Added `FPSceneViewGrid`, a disposable editor grid provider using an owned preview scene and explicit SceneView camera scope, for FP_Parametric and other authoring tools.
  - Added Edit Mode grid registration and camera filtering; destroyed scoped cameras cannot expose their grid to other views.
  - Grid Render Graph passes now snapshot per-grid property blocks, preserve the shared material, declare blend/depth access, and dispose owned quad meshes.
  - Validated the grid integration in Unity 6000.6.0f1 / URP 17.6.0 with 10 focused Edit Mode tests and pixel comparisons confirming target-camera drawing, other-camera isolation, and unchanged material state.
  - Added `FPFileShareException` with stable failure categories and HTTP status for runtime caller diagnostics, including blocked HTTP policy, token rejection, conflict, size/checksum rejection, timeout/connection failure and invalid receipts. Cancellation remains `OperationCanceledException`; no application security settings are changed.
  - Added the optional FileShare runtime sender and Editor receiver window under FuzzPhyte > Utility > Editor > File Share, with manual pairing, streamed uploads, SHA-256 receipts, duplicate-safe transfer IDs, bounded uploads, cancellation cleanup, and explicit import of received data files. Includes loopback Edit Mode integration tests and setup documentation.
  - Added bulk Project texture selection and drag-and-drop to the Header Options Alt-click icon palette, preserving existing order and skipping duplicates and non-texture items.

### [1.1.1] Changed

- Shortened FileShare receiver tokens to 12 unambiguous random characters, accepting lowercase and optional spaces/dashes for manual entry while retaining legacy token compatibility. Throttle invalid-token responses; tokens still rotate on receiver restart.
- Resolve the New Hierarchy stylesheet by its Unity asset GUID so header backgrounds load from both Assets checkouts and installed UPM packages without relying on package-location detection.
- Inspector scene-reference clicks now reveal containing closed FP Header sections and replay the highlight without changing selection, for UI Toolkit ObjectFields and standard IMGUI serialized reference fields.
- Selecting an object now reveals all containing closed FP Header sections, including outer sections when the nearest header is already open. Unrelated sections stay closed, and the selection ping is deferred until the hierarchy refreshes.
- Preserved Unity 6000.6 New Hierarchy ping and selection highlights by moving FP Header backgrounds behind row content and hiding them during native highlights. Header controls now retain full opacity despite headers being inactive GameObjects; recycled ordinary rows keep Unity-owned styling.
- Made automatic FP Utility startup updates opt-in with **Auto Update FP_Utility**, defaulting off directly below **Show Startup Messages**. The popup and background update preferences are independent; enabling auto-update retains the next-session startup timing. Startup text now reflects the update setting.

## [1.1.0]-2026-09-15

### [1.1.0] Added

- Added a native Hierarchy Icon Override panel to FP Header Options for applying or clearing project-owned custom icons on selected ordinary scene GameObjects, with Undo, multi-selection, and optional recursive child processing that defaults off.
- Added external image import for hierarchy icons through a user-selected project-owned `Assets` location. Valid FP Header objects remain excluded so existing header behavior is unchanged.
- Added Unity 6000.6 New Hierarchy rendering through the public UI Toolkit hierarchy binding API while retaining the classic IMGUI Hierarchy path. Header colors, foldout state, section visibility, and selection behavior are shared across both modes.
- Added a project-scoped Alt-click icon palette to Header Options. Hold Alt and left-click an ordinary GameObject in either Hierarchy to apply or clear a palette icon without recursively changing children; FP Header objects remain excluded.
- Added a collapsible, drag-reorderable Alt-click palette whose persisted order is shared by the Hierarchy popup.
- Completed the package-only `Move Icon Assets` command so it copies texture assets from both `Editor/Gizmos` and `Editor/Icons` into `Assets/Gizmos/FP` through Unity's asset database while preserving existing same-named project assets.

### [1.1.0] Changed

- Incorporated 1.0.5 Asset Tracer, FuzzPhyte cyan owner details, cleanup documentation, and local ElevenLabs atomic-save hardening while preserving the 1.1.0 Header features.

- Incorporated all changes from 1.0.4, including guarded ElevenLabs generation, CLI prepare/execute/status/resume, durable response caching, and Unity analyzer fixes.
- Synchronized README, internal Readme.asset, and package metadata to 1.1.0 while retaining the Header and Alt-click icon workflows. Unity 6000.6 New Hierarchy code remains conditionally compiled; the declared package minimum remains Unity 6000.3.5f1.

## [1.0.5]-2026-09-15

### [1.0.5] Added

- Added FP Asset Tracer at `FuzzPhyte/Utility/Editor/Debug/Asset Tracer` and in the Project asset context menu, with cancellable direct/indirect dependency scans, filtering, dependency-chain details, and saved serialized reference inspection.
- Added missing-prefab override review and explicit cleanup workflows, including Unity Undo for native unused-override cleanup and recoverable backups for closed-asset cleanup.

### [1.0.5] Changed

- Highlighted traced GameObject and prefab-owner details with the shared FuzzPhyte cyan color while keeping copied reports as plain text.

- Standardized Asset Tracer naming and the `FuzzPhyte.Utility.Editor` namespace, removed the imported project-specific scene exception, and moved cleanup backups to `Library/FP_Utility/AssetTracerCleanup`.
- Documented Asset Tracer usage, cleanup safeguards, recovery, and dependency-scan limitations in its guide, README, and internal Readme.asset.
- Synchronized package metadata, README, and internal Readme.asset to version 1.0.5.

### [1.0.5] Fixed

- Hardened local ElevenLabs atomic saves with at most three replacement attempts (50/150 ms waits), retained staging files on failure, and structured local CLI diagnostics including destination, operation, exception type/HResult, attributes, and full stack. No provider retry or delete-then-move fallback is introduced.
- Added independent filesystem tests for transient/persistent replacement failures, Windows sharing locks, read-only destinations, output collisions, and staging errors.

## [1.0.4]-2026-09-08

### [1.0.4] Added

- Added shared ElevenLabs/OpenAI generation service, offline manifests with exact text and voice IDs, explicit manifest authorization, and request/input-character limits.
- Added durable per-request reservations and response caching, immediate per-clip saving, import-only resume, uncertain-outcome retry blocking, and explicit hash-based reuse of existing clips.
- Added prepare, execute, status, and resume PowerShell commands using the connected Unity Editor, plus focused Edit Mode regression tests without paid provider calls.

- Added the Label Display system and sample, contributed by [@AustinKazooie](https://github.com/AustinKazooie) in [PR #2](https://github.com/JShull/FP_Utility/pull/2), FP_Utility's first external contribution.
- Added mandatory sample assembly-portability checks and a Unity compilation-state gate before promotion, including automation entry points and regression coverage for inherited assembly boundaries.

- Added `FuzzPhyte/Utility/Editor/Testing/Contribution Validator`, an option-driven review workspace with folder scope, deterministic random sampling, configurable naming/assembly/namespace/header/runtime/identity/cleanliness checks, in-window evidence, source navigation, and Markdown report export.
- Added guarded sample promotion from a validated staging folder into `Samples~`, including validation fingerprints, manifest preview and update, recoverable backups, transactional failure rollback, and explicit rollback of the last successful promotion.
- Added focused Edit Mode coverage for header inspection/replacement, deterministic contribution sampling and rule evidence, sample manifest editing, and sample promotion/rollback.

### [1.0.4] Changed

- Updated the existing ElevenLabs Text to Speech window with separate translation and speech preparation, speech-only input, manifest review, and guarded execution. Paired audio and optional FP_Vocab remain available.
- Synchronized package metadata, README, and internal Readme.asset to version 1.0.4.

- Renamed the LabelDisplay JSON data file from `Capsules.cs` to `LabelJsonLine.cs`, preserving its types and asset GUID.
- Moved the LabelDisplay sample assets and `Label_Test` component into `Samples~/LabelDisplaySample`, added a sample assembly definition, and registered **Label Display Sample** in Package Manager.
- Refactored `FPScriptHeaderEditorWindow` to share its configured header, inspection, encoding, line-ending, and replacement behavior with contribution validation and to accept failed script paths directly from the validator.

### [1.0.4] Fixed

- Resolved Unity 6.6 analyzer warnings by explicitly excluding the audio-combine waveform cache from serialization, using Unity's current-assembly API in the debug scanner on Unity 6.5+, and discovering FP_Data subclasses through TypeCache in the data factory.

## [1.0.3]-2026-09-01

### [1.0.3] Added

- Added `FP_ArticulationGrabMotion`, an `FP_MotionBase`-derived bridge that
  follows a tracked pose with a kinematic Rigidbody anchor and connects it to
  an `ArticulationBody` through a runtime `ConfigurableJoint`.
- Added public grab, release, retarget, reconfigure, and joint-rebuild endpoints,
  plus C# and UnityEvent notifications for grab lifecycle, joint breaks,
  tracking errors, configuration failures, and state changes.
- Added focused Play Mode coverage for joint creation, tracked-anchor following,
  release cleanup, and invalid configuration handling.
- Added an optional startup-only articulation snap that aligns the physical grab
  point to the follow target before creating the physics constraint.
- Added focused Play Mode coverage for cached-video path assignment, empty-path
  failure handling, and Unity playback lifecycle callbacks.

### [1.0.3] Changed

- Made shared mesh-preview framing scale to the mesh's actual bounds instead of
  imposing a `0.1`-unit minimum, and added common multiplicative zoom limits
  for both very small and ordinary meshes.
- Updated `FPVideoPlayerPathReceiver` to pass raw local paths to `VideoPlayer`,
  emit started playback only from Unity's `started` callback, and surface native
  playback errors through the existing failure event. Playback requests now
  restart completed non-looping videos, disable frame skipping by default, and
  report a one-shot frame/time progression check after playback starts.
- Updated the internal readme.asset to match the existing readme.md

## [1.0.2]-2026-08-16

### [1.0.2] Added

- [@JShull](https://github.com/jshull)
  - Samples updated with Audio recorded over the last two years at home by John Shull
  - Added `FuzzPhyte/Utility/Editor/Remove CS`, an Undo-aware scene hierarchy cleanup window that removes attached programming scripts while preserving   visual and animation components, with separate keep/remove controls for `AudioSource` and UI/Text components.
  - Added a runtime-safe hierarchy OBJ package generator based on the Combine Meshes source rules, with root-local transforms, submesh preservation,   skinned-mesh baking, optional collider geometry, MTL colors, optional PNG textures, and configurable vertex/texture limits.
  - Added cross-platform binary-file delivery with Blob-backed WebGL downloads, the iOS Files export picker, and unique `Application.persistentDataPath`   output on other platforms.
  - Added Save File prompts in the Unity Editor and Windows standalone players, including clean cancellation and a reusable platform-save handler for host   integrations.
  - Added focused Edit Mode coverage for multi-submesh runtime OBJ ZIP generation and vertex-limit rejection.
  - Added an ElevenLabs Text to Speech editor window that loads account voices, translates text between English, Spanish, and French through the OpenAI   Responses API, and imports paired original/translated MP3 assets into a selected Unity Assets folder.
  - Added ElevenLabs API key controls to the FP Keys Manager using local Unity `EditorPrefs` storage.
  - Reused the FP Keys Manager OpenAI API key, organization ID, and project ID for editor translation requests, with `gpt-4o-mini` as the editable default   translation model.
  - Changed the default ElevenLabs text-to-speech model to `eleven_v3` while preserving an editable model field.
  - Unified single and batch operation into one collapsible request list, where the same controls handle one or many original/translated ElevenLabs audio   pairs.
  - Added append-style markdown import and markdown export for Person, Translation Model, Language, and optional Color sections.
  - Added per-item Clear and Remove controls plus a confirmed Clear All action.
  - Changed Base File Name derivation to always use the English form and added a `Color_` prefix for items imported from or marked as Color.
  - Added an editable Voice Name filename suffix so generated assets use `{English Base File Name}_{Variant}_{Language}_{Voice Name}.mp3`.
  - Added optional FP_Vocab pair generation through FP_Utility EDU, including shared level/CEFR/category settings, MP3 filename UniqueIDs, Word Audio references, language values, and reciprocal Translations links.

### [1.0.2] Changed

- Made the Remove CS target list collapsible and added a non-destructive scene-copy workflow with an editable new-scene name, explicit project folder and full path preview, new/existing scene destinations, complete prefab unpacking, scene-only source filtering, and open-or-highlight completion behavior.
- Migrated the remaining FP_Utility `GetInstanceID()` identity paths to `EntityId`, including Remove CS hierarchy deduplication, OBJ atlas material mappings, hierarchy expansion, and GUID conversion helpers. Legacy integer GUID helpers and Unity 6.3's integer-only hierarchy callback remain as narrow compatibility wrappers.

## [1.0.1]-2026-08-09

### 1.0.1 Added

- [@JShull](https://github.com/jshull)
  - Mesh OBJ export
    - Added public `FPMeshExportSource`, `FPMeshExportOptions`, and `FPMeshExportFacade` types so other FP packages can export batches through the shared OBJ writer.
    - Added runtime texture snapshot fallback for OBJ material export when textures do not have project asset paths.
  - Mesh Combine Tool
    - Added public editor APIs for opening the Combine Meshes window with preloaded loose source objects and configurable OBJ atlas export defaults.
    - Updated the preloaded loose source workflow to clear existing loose source objects before applying the new source set.
  - Invert Mesh Tool
    - Added `FuzzPhyte/Utility/Mesh/Invert Mesh` for creating and saving an inside-out copy of a Mesh asset or a mesh referenced by a scene or prefab object.
    - Added a Project-window asset action at `Assets/FuzzPhyte/Invert Mesh and Save...`.
    - Centralized winding, normal, tangent-handedness, and blend-shape normal inversion so Combine Meshes uses the same implementation.

### 1.0.1 Modified

- [@JShull](https://github.com/jshull)
  - FP_HHeader.cs tweaks
    - Works better with external tools like vHierarchy now
    - Setup to function better for later updates to Unity

## [1.0.0] - 2026-07-01

### 1.0.0 Added

- [@JShull](https://github.com/jshull)
  - FP Readme Tool
    - Added inline Markdown link support for readme body text using `[Label](target)` syntax.
    - Added Unity menu link support for readme links, including `menu:` / `unity-menu:` targets and direct `FuzzPhyte/...` menu paths.
    - Added overview-level readme links so the top readme area can include clickable web or tool links below the package overview.
    - Added optional section separators, larger section heading rendering, and builder controls for expanding or collapsing all sections.
    - Added a footer help toggle for inline link syntax so the help text can be shown once at the bottom of the Readme Builder instead of repeated in every section.
  - FP Utility package startup
    - Added an editor session startup check for UPM-loaded FP Utility packages.
    - Added a package startup message toggle under `FuzzPhyte/Utility/Package Messages/Show Startup Messages`.
    - Added a custom startup message popup that uses the package `Editor/Gizmos/FP_BanditWorks.png` image.
    - Added automatic selection and pinging of the package-root `Readme` FP Readme Asset after the startup message closes.
  - FP Video Sphere Generator
    - Added a right-side mesh preview panel for generated sphere, ellipsoid, and quad video surfaces.
    - Added preview camera projection, invert orbit, vertex overlay, edge overlay, orbit gizmo, scene orientation gizmo, and scroll-wheel zoom controls.
  - FP Action-Event Scanner documentation
    - Added README documentation for scanning `event`, `delegate`, and `Action` usage across FuzzPhyte package folders.

### 1.0.0 Modified

- [@JShull](https://github.com/jshull)
  - FP Readme Asset inspector
    - Updated readme link rendering so HTTP links keep the normal link color while Unity menu links use `FP_Utility_Editor.WarningColor`.
    - Updated inline link layout to preserve normal word spacing and draw clickable link overlays on the same visual line as surrounding text.
    - Updated the package `Readme.asset` content and visual section layout for the current utility tool set.
  - FP SVG Extruder
    - Updated UI dividers to use the shared warning-color mesh tool separator style.
    - Replaced the vertical preview height slider with scroll-wheel preview scaling in the preview panel.
    - Added a collapsible Regions panel and preview overlay stats for regions, included regions, and preview pixel height.
  - FP Video Sphere Generator
    - Reworked the window into the same left-parameter / right-preview layout used by the mesh tools.
    - Moved generation actions into a stable lower action area and added spacing to prevent the Scene Output controls from clipping.
  - Package update checks
    - Added targeted update checking for `com.fuzzphyte.utility` when the package startup session check runs.
    - Updated package update request monitoring so it waits for all package requests to finish before logging results and detaching from editor updates.
  - Documentation
    - Added README coverage for the FP Video Sphere Generator and FP Action-Event Scanner workflows.
    - Updated package readme links and menu references for the current FuzzPhyte utility navigation.
  - `package.json`
    - Version bumped to `1.0.0`.
    - Added Unity Entities package dependencies used by the current utility package.

### 1.0.0 Removed

- [@JShull](https://github.com/jshull)
  - Removed the bundled `CoordinateSharp` precompiled library assets and cleared the runtime assembly definition's `CoordinateSharp.dll` reference.

## [0.9.7] - 2026-05-27

### 0.9.7 Added

- [@JShull](https://github.com/jshull)
  - FP Audio Combine Tool
    - Added an editor-only multi-clip audio combine workflow under `FuzzPhyte/Utility/Audio/Combine Tool`.
    - Added a split layout with a left parameter stack and right timeline viewer so each clip's settings line up with its visual waveform row.
    - Added `FPAudioCombineData` ScriptableObject support for saving and reloading combine stacks, mix settings, export bookends, colors, gain, fades, lock states, and mute states.
    - Added drag-and-drop AudioClip import into the stack, direct clip dragging in the viewer, stack auto-layout, and protected stack clearing with a confirmation popup.
    - Added per-clip gain, mute, lock, generated or user-assigned clip colors, export start/end bookends, and normalized mix export.
    - Added per-clip fade in/out controls with timeline handles for fade duration and curve handles for `In C` / `Out C` fade shape.

### 0.9.7 Modified

- [@JShull](https://github.com/jshull)
  - FP Audio Combine Tool preview/export
    - Updated combined preview generation to use an imported temporary WAV preview asset path when available, improving Unity editor preview reliability before export.
    - Updated waveform drawing and preview/export paths to reflect per-clip gain, fades, mute state, and export bookends.
    - Added fallback handling for compressed AudioClip waveform reads so compressed clips do not repeatedly spam `AudioClip.GetData()` errors in the editor.
  - FP Audio Segment Tool
    - Updated the playhead visual to match the combine tool and set default waveform thickness to `1`.
    - Added region-aware segment preview so mute/cut regions can be auditioned before export.
  - `README.md`
    - Updated audio tool documentation for the current Segment Tool and Combine Tool workflows.
  - `package.json`
    - Version bumped to `0.9.7`.

## [0.9.6] - 2026-05-22

### 0.9.6 Added

- [@JShull](https://github.com/jshull)
  - Mesh Slicer editor workflow
    - Added `FPMeshSlicerWindow.cs` under `FuzzPhyte/Utility/Mesh/Mesh Slicer`.
    - Added source mesh slicing with adjustable plane position and rotation, positive/negative/both preview visibility, and keep-positive, keep-negative, or keep-both output modes.
    - Added optional slice hole repair for closed cut loops without external library dependencies.
    - Added plane movement and rotation handles, axis-constrained movement, plane front/back colors, plane outline rendering, hover feedback, and Undo support for slicer interactions.
  - Shared mesh preview tooling
    - Added `FPMeshPreviewEditorUtility.cs` for common mesh preview colors, projection settings, Unity-style orbit handling, vertex and edge overlays, section dividers, and scene orientation triad drawing.
    - Added shared `Perspective` / `Orthographic`, `Invert Camera Orbit`, `Show Vertices`, and `Show Edges` preview options across mesh tools.

### 0.9.6 Modified

- [@JShull](https://github.com/jshull)
  - Mesh editor menu organization
    - Moved mesh tools under `FuzzPhyte/Utility/Mesh`.
    - Renamed editor window entries to `Combine Meshes`, `Convex Generator`, `Mesh Slicer`, and `Mesh Generator`.
  - `FPSimpleConvexGeneratorWindow.cs`
    - Added `Include Children` source control with a default of disabled.
    - Updated preview camera controls to use the shared mesh preview utility.
  - `FPMeshCombineEditor.cs`
    - Added a right-side preview panel with shared camera controls, source overlay, vertex overlay, and edge overlay options.
  - `FPMeshGeneratorWindow.cs`
    - Added a right-side mesh preview panel with shared camera controls, vertex overlay, and edge overlay options.
  - `README.md`
    - Updated mesh tool documentation for the new menu paths, current window names, Mesh Slicer workflow, and shared preview controls.
  - `package.json`
    - Version bumped to `0.9.6`.

## [0.9.5] - 2026-05-06

### 0.9.5 Added

- [@JShull](https://github.com/jshull)
  - FP Scene Asset Tool bulk import workflows
    - Added a Bulk Audio Import Settings panel for selected AudioClip assets, including load type, preload audio data, load in background, compression format, and quality.
    - Added active build target audio sample setting overrides so batch audio changes can be applied per build platform.
    - Added in-tool undo support for restoring previous audio import settings and platform override state.
    - Added README documentation for bulk texture and bulk audio import settings.

### 0.9.5 Modified

- [@JShull](https://github.com/jshull)
  - `FPSceneAssetLister.cs`
    - Texture and audio import settings panels now only appear when selected assets include matching importer types.
  - `package.json`
    - Version bumped to `0.9.5`.

## [0.9.4] - 2026-04-29

### 0.9.4 Added

- [@JShull](https://github.com/jshull)
  - FP Scene Asset Tool texture import workflow
    - Added a Texture Import Settings panel to `FPSceneAssetLister.cs` for applying a selected max texture size to selected scene texture assets.
    - Added support for selected assets backed by `TextureImporter`, including Texture2D and Sprite entries.
    - Added an in-tool undo action for restoring the previous max texture size values from the last batch update.

### 0.9.4 Modified

- [@JShull](https://github.com/jshull)
  - `FPSceneAssetLister.cs`
    - Moved the JSON file name input to the bottom export row beside the Save to JSON button.
  - `package.json`
    - Version bumped to `0.9.4`.

## [0.9.3] - 2026-04-23

### 0.9.3 Added

- [@JShull](https://github.com/jshull)
  - Runtime video manifest and cache pipeline
    - Added `FPVideoManifestModels.cs` to define runtime manifest entries, local cache metadata, request results, and related video events.
    - Added `FPVideoRuntimeConfig.cs` as a ScriptableObject for manifest URL, cache folder names, validation policy, and preload options.
    - Added `FPVideoCacheManager.cs` to fetch the remote manifest, validate local cached files, download missing or outdated videos, and resolve local playback paths.
    - Added `FPVideoDownloadUtility.cs` for download-to-disk temp file handling and `FPVideoHashUtility.cs` for SHA256 validation.
    - Added `FPVideoPlaybackResolver.cs` as a small runtime resolver surface for playback consumers.
  - Bootstrap, testing, and playback hookup flow
    - Added `FPVideoCacheBootstrap.cs` as a MonoBehaviour entry point for initialization, requests, preloading, and runtime event relays.
    - Added `FPVideoCacheTester.cs` with startup toggles and `ContextMenu` actions for initialization, preload, request, and cache checks from the inspector.
    - Added `FPVideoDownloadListenerExample.cs` as an example C# subscriber for request and download lifecycle events.
    - Added `FPVideoSimpleEventBridge.cs` to expose simple inspector-friendly events for video id, resolved local path, success state, cache source, download state, and error message.
    - Added `FPVideoPlayerPathReceiver.cs` for direct drag-and-drop wiring from resolved local file paths into a Unity `VideoPlayer`.
  - Editor manifest generation
    - Added `FPVideoHashEditor.cs` under `Editor/Video` to build Azure Blob manifest JSON entries with file name, hash, size, and generated blob URLs.

### 0.9.3 Modified

- [@JShull](https://github.com/jshull)
  - `package.json`
    - Version bumped to `0.9.3`.

## [0.9.2] - 2026-03-24

### 0.9.2 Fixed

- [@JShull](https://github.com/jshull)
  - Mesh grid editor regeneration stability
    - Deferred `FPMeshGridInstance` auto-regeneration out of `OnValidate` to avoid unsafe editor reload timing.
    - Deferred cleanup of transient generated meshes in editor workflows to prevent `DestroyImmediate` errors during validation and reload callbacks.
  - Unity 6 API housekeeping
    - Replaced deprecated `FindObjectsByType` overloads that required `FindObjectsSortMode`.
    - Migrated mesh picker cache tracking to `EntityId`-based dictionaries instead of relying on deprecated `GetInstanceID()` usage.
    - Updated global object lookup helpers to use object-based `GlobalObjectId.GetGlobalObjectIdSlow(...)` calls.
    - Added narrow compatibility guards around legacy editor callback paths that still expose `instanceID`-based APIs, avoiding compiler warnings without changing hierarchy behavior.

## [0.9.1] - 2026-03-16

### 0.9.1 Added

- [@JShull](https://github.com/jshull)
  - Mesh generation and authoring workflow
    - Added `FPMeshGridBuilder.cs` for procedural rectangular grid surface generation.
    - Added `FPMeshGridData.cs` as an `FP_Data` asset for storing grid, heightmap, and processing settings.
    - Added `FPMeshGridInstance.cs` for scene-based regeneration from mesh grid data assets.
    - Added `FPMeshGeneratorWindow.cs` under `FuzzPhyte/Utility/Rendering/FP Mesh Generator`.
    - Added `FPMeshGridInstanceEditor.cs` for inspector and menu-driven regeneration of selected mesh grid instances.
  - Heightmap deformation and processing
    - Added `FPMeshHeightmapUtility.cs` for UV-based heightmap sampling and mesh displacement.
    - Added non-destructive height processing controls including remap, rectangular/radial falloff, and terracing.
  - Heightmap editor and brush presets
    - Added `FPHeightmapEditorWindow.cs` as a dedicated editor workspace for heightmap preview, histogram inspection, and brush-based editing on a working copy.
    - Added `FPHeightBrushData.cs` as an `FP_Data` asset for reusable brush presets, including optional PNG mask support.

### 0.9.1 Modified

- [@JShull](https://github.com/jshull)
  - `package.json`
    - Version bumped to `0.9.1`.
  - `FPMeshGeneratorWindow.cs`
    - Save flow now promotes the live generated mesh and rebinds scene `MeshFilter` and `MeshCollider` references to the saved asset.
    - Added auto-update support for the last generated preview object.
    - Added integration with the heightmap editor and mesh data assets.
  - `FPMeshGridData.cs`
    - Added change notifications so linked mesh instances can auto-regenerate in edit mode when data assets change.
  - `FPHeightmapEditorWindow.cs`
    - Reworked the layout into a 25/75 split with parameter and histogram containers on the left and a larger painting canvas on the right.
    - Added non-destructive working-copy creation, PNG export, brush preview overlay, optional PNG mask brushes, and brush rotation.

## [0.9.0] - 2026-03-06

### 0.9.0 Added

- [@JShull](https://github.com/jshull)
  - FP_HHeaderMeshPickerCache.cs
    - Added a Scene view mesh-picking cache for collapsed headers so hidden hierarchy items can still be selected from the Scene view.
  - FP_HHeaderWindow.cs
    - Added a `FuzzPhyte/Header/Header Options` editor window for assigning and applying `FP_HHeaderData` assets without relying only on the asset context menu.

### 0.9.0 Modified

- [@JShull](https://github.com/jshull)
  - FP_HHeader.cs
    - Improved scene-open restore flow to force a full visual refresh and then reapply cached collapsed states.
    - Expanded collapsed headers automatically when selecting grouped objects.
    - Added support for applying `FP_HHeaderData` assets from shared editor paths.
    - Header background now uses the configured collapsed color while closed.
  - FP_HHeaderData.cs
    - Collapsed color is now reflected in the header row background when a header is closed.
  - FPSceneAssetLister.cs
    - Added a per-asset scene usage count column so deduplicated assets can still show how many scene objects reference them.
    - Refined the asset list header layout to better support quick parsing of scan results.
  - README.md
    - Added documentation for FP Header and FP Scene Asset Tool usage and menu options.
  - package.json
    - Version bumped to `0.9.0`.

## [0.8.5] - 2026-02-26

### 0.8.5 Added

- [@JShull](https://github.com/jshull)
  - Openness Functionality
    - FP_OpennessProviderHinge
    - FP_OpennessProviderSlide
    - FP_OpennessTickDriver
    - FP_OpennessStateTracker
    - FP_OpennessInteractionBridge
  - Openness Samples
    - See Samples folder/Openness

## [0.8.0] - 2026-01-27

### 0.8.0 Added

- [@JShull](https://github.com/jshull)
  - FP_TickSystem.cs
    - Way to centralize management of various uses of our own tick system that's just bootstrapped to Unity
    - still relies on Update/FixedUpdate/LateUpdate and/or your own interval (which uses one of those three as a base)
  - FP_BinderBase.cs
    - Binder Base class: Interface solution for Bind/UnBind/ResetBind/IsBound

### 0.8.0 Modified

- [@JShull](https://github.com/jshull)
  - FP_Timer.cs
    - Works now with updates associated with Priority Queue
  - PriorityQueue.cs
    - Better Error catching for Queue/Dequeue and managing Down/up Heap (better code broken up)
  - FPBootStrapper.cs
    - cleaning up code that was already commented out
  - FP_ScreenRegionGameViewDebug.cs
    - Removing UnityEditor dependency and instead using Unity Code compilation to manage #Unity_Editor needs

## [0.7.0] - 2026-01-07

### 0.7.0 Added

- [@JShull](https://github.com/jshull)
  - FP_ScreenRegionAsset.cs
    - A scriptable object that holds FP_ScreenRegion struct data in an array
  - FP_ScreenRegionGameViewDebug.cs
    - An editor only script that debugs and shows you your screen region you've confined some operation to

### 0.7.0 Modified

- [@JShull](https://github.com/jshull)
  - FP_UtilityData.cs
    - Includes a new struct for 'FP_ScreenRegion'

## [0.6.4] - 2025-12-09

### 0.6.4 Added

- [@JShull](https://github.com/jshull)
  - FPGlobalBootstrap.cs
    - Will update after the FPBootstrapper.cs classes are implemented to go 'find' all of them and run their code for OnSceneLoad
  - FPDebugHelp.cs
    - Editor script for various editor searches, this one currently has a way to look for Runtime Generics that would return InGenericTypeChain = true which can cause issues.
    - Run it from FuzzPhyte/Utility/Editor/Debug

### 0.6.4 Modified

- [@JShull](https://github.com/jshull)
  - FPBootstrapper.cs
    - Removed the '[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]' requirement on InitializeAfterAwake as this won't work on generics
  - FPExecutionOrder.cs
    - Added in the FPGlobalBootstrap.cs

## [0.6.3] - 2025-09-20

### 0.6.3 Removed

- [@JShull](https://github.com/jshull)
  - Anything previously under the Animation sub folder was moved to a new Unity package to clean up dependency issues associated with further development
  - **Follow Spline** system was moved to a new package
    - FPSplineCommandMarker.cs
    - FPSplineFollowBehaviour.cs
    - FPSplineFollowClip.cs
    - FPSplineFollower.cs
    - FPSplineFollowerReceiver.cs
  - **IK** system was moved to a new package
    - FPIKManager.cs
  - **Injection** script was moved to a new package
    - FPAnimationInjector.cs

## [0.6.2] - 2025-08-12

### 0.6.2 Added

- [@JShull](https://github.com/jshull)
  - **Follow Spline** Timeline system that allows us to control a spline following system via timeline markers and parameters.
    - FPSplineCommandMarker.cs
    - FPSplineFollowBehaviour.cs
    - FPSplineFollowClip.cs
    - FPSplineFollower.cs
    - FPSplineFollowerReceiver.cs
  - **Sample Updates**
    - FPSplineFollow under the FollowSpline Folder

## [0.6.1] - 2025-07-11

### 0.6.1 Added

- [@JShull](https://github.com/jshull)
  - **Sample Updates**
    - iOS Plugin to support I/O native iOS for Markdown/Json/Wav

## [0.6.0] - 2025-07-03

### 0.6.0 Added

- [@JShull](https://github.com/jshull)
  - **Skybox Shader Transition Sample**
  - **ShaderGraph Dependency**

### 0.6.0 Modified

- [@JShull](https://github.com/jshull)
  - **FPUnityDefine.cs**
    - Fixed GetDefines and SetDefines function to use updated PlayerSettings requests that rely on UnityEditor.Build.NamedBuildTarget
  
## [0.5.0] - 2025-03-06

### 0.5.0 Added

- [@JShull](https://github.com/jshull)
  - **FPIKManager.cs**
    - Simple Mono class for managing a head and left/right hand IK. Based on simple use cases, visual interior/exterior cone, and distance checks
  - **FPIKManagerEditor.cs**
    - Editor class that works with the FPIKManager
  - **FPGizmoDraw.cs**
    - New static class designed around Gizmo creations for various meshes
    - GenerateConeMesh(segments,height,angle,bothSideUV=false)
  - An IK Sample for demonstrating how to use the FPIKManager.cs class
    - *SamplesURP\IK\testAnim.unity*

### 0.5.0 Changed

- [@JShull](https://github.com/jshull)
  - **FP_Utility_Editor.cs**
    - Modified DrawUIBox to include indent left/right parameters

## [0.4.5] - 2024-9-01 / 2024-11-04

### 0.4.5 Added

- [@JShull](https://github.com/jshull)
  - **FP_HHeader.cs**
    - New static class for managing foldout states and header colors in the Unity Editor
    - Supports editor initialization, hierarchy updates, and selection change monitoring
  - **FPUtilCameraControl.cs**
    - Added new utility script for camera control functionality
  - **LanguageLevel Enum**
    - Added to `FP_UtilityData.cs` for categorizing language levels
  - **FPBuildProcessor.cs**
    - Added build processor for removing tagged components from runtime scenes

### 0.4.5 Changed

- [@JShull](https://github.com/jshull)
  - **Boot Strapper**
    - Refactored to use `FindObjectsOfType` instead of the obsolete `FindObjectOfType`
  - **FPSystemBase**
    - `AfterLastUpdateActive` property set to public
  - **FP_UtilityData.cs**
    - Added a static function to populate `TMP_DropDown` options from any generic enum
  - **FPUnityDefine.cs**
    - Updated to use the latest render pipeline functions, replacing deprecated `renderPipelineAsset` calls
  - **FP Utility Editor**
    - Abstract dropdown class moved to runtime design for improved flexibility
  - **Editor-Only Updates**
    - Adjusted `FP_EditorOnly.cs` for editor-specific functionality
    - Reorganized scripts for better package structure

## [0.4.3] - 2024-8-16 / 2024-8-29

### 0.4.3 Changed

- [@JShull](https://github.com/jshull)
  - FP_Timer.cs
    - Added in multiple ways to StartTimer with different parameters
    - Int
    - String
    - Float
  - FP_FactoryItemEditor.cs
    - Added in Vector3 Support for Default FP_Data related Scriptable Objects 

## [0.4.2] - 2024-6-11

### 0.4.2 Added

- [@JShull](https://github.com/jshull)
  - FP_Data.cs
    - Base derived ScriptableObject class
    - Setting up for the long haul tied to FP_Utility and now FP_Data
  - FP_ItemFactoryEditor.cs
    - Editor tool that lets you generate scriptable objects derived from FP_Data.cs
    - Open it up via FuzzPhyte Window
  - FP_UniqueGenerator.cs
    - Generates an ascii based unique index based on two strings and a Unity Color
    - Encoder and Decoder built into static class
    - used in all FP_Data derived classes
  - FontSettings.cs
    - ScriptableObject derived from FP_Data that holds font related information

### 0.4.2 Changed

- [@JShull](https://github.com/jshull)
  - FP_Theme.cs
    - Reworking information contained within like references to FontSettings.cs
    - Better headers/tooltips
    - Derived from FP_Data.cs
  - FP_Utility_Editor.cs
    - Moved some GUIStyle functions to the FP_UtilityData class
      - Obsolete method tags added - will burn them out over the next update or two
  - FP_UtilityData.cs
    - Added GUIStyles from FP_Utility_Editor.cs
    - new Enums
      - FP_Role
      - MotionState
      - DialogueState
      - FP_Ethnicity
      - FontSettingLabel
      - EmotionalState
    - modified Enums
      - OverlayType
      - NPCHackState
      - NPCHackTalkingState
      - FP_Gender got overhauled

## [0.4.1] - 2024-5-28

### 0.4.1 Added

- [@JShull](https://github.com/jshull)
  - FP_DepthRenderFeature.cs
    - Quick way for a Depth Mask in URP
    - This is a scriptable render pipeline script so you will need the correct package imports
    - Requires the use of the DepthMaskShader.shader/material
  - Updated SamplesURP
    - Includes a DepthMask sub folder with the above scripts/shaders etc

## [0.4.0] - 2024-3-8

### 0.4.0 Added

- [@JShull](https://github.com/jshull)
  - FP_RampAudio.cs
    - Way to fade in and fade out
    - Clamp audio with different start/end values
    - Save time on Audio Editing by using this simple script
  - Updated SamplesURP
    - FP_AudioFadeInOut.unity sample scene for audio
    - FP_Tester.cs: help initialize and start the audio processes using the FP_Timer script

## [0.3.2] - 2024-3-2

### 0.3.2 Added

- [@JShull](https://github.com/jshull)
  - Static Class FPGenerateTag.cs
    - Adds a way to add tags to the current project settings
    - Adds a way to remove tags to the current project settings
  - Interface IFPProductEditorUtility
    - Return ProductName and Product Asset Samples Path
  - Static Class FPUnityDefine.cs
    - Adds a way for me to alter and later on add/remove different #defines
  - Added in IFPWebGL Interface for Javascript WebGL Needs

### 0.3.2 Changed

- [@JShull](https://github.com/jshull)
  - Added a function 'CreateAssetsFolder' in FP_Utility_Editor.cs
    - This will generate an assets folder anywhere under the .Assets folder
    - Added to make it consistent on when a Menu system would generate Scriptable Objects from the editor-menu system

## [0.3.1] - 2024-1-25

### 0.3.1 Added

- [@JShull](https://github.com/jshull).
  - FP_SavWav.cs
    - added a SavWav class from another older project
  - FP_AudioUtils.cs
    - Way to grab audio from various sources and then utilizes the FP_SavWav to save it.

## [0.3.0] - 2023-11-12

### 0.3.0 Changed

- [@JShull](https://github.com/jshull).
  - FP_UtilityData.cs
    - enum SequenceStatus has been moved from the FP_Chain repository to this script

### 0.3.0 Added

- [@JShull](https://github.com/jshull).
  - Moved Chain Editor utility in to this repository
  - FP_Utility_Editor.cs
    - Nice Editor script for building Unity Editor boxes and other visual things
    - Used mainly in the Chain Package but can be used in other editor tool. 
  - Added in FP_UtilityDraw.cs
    - Helps with Debug.Draw tied to MonoBehaviour 

## [0.2.0] - 2023-11-11

### 0.2.0 Changed

- [@JShull](https://github.com/jshull).
  - Moved the EDU core scripts to their own repository/package
  - New base folders for future packages to be removed and made independent
  - Cleaned up references and dependencies
  - Added in other generic Utility classes by folder
    - Meta
    - Game
    - Notification
    - RandomFacts
  - FP_UtilityData.cs
    - Modifications for data and static values tied to:
      - Unit Square
      - Unit Sphere
      - Unit Circle

### 0.2.0 Fixed

- None...

### 0.2.0 Removed

- EDU base is it's own package

## [0.1.0] - 2023-11-01

### 0.1.0 Added

- [@JShull](https://github.com/jshull).
  - Moved all test files to a Unity Package Distribution
  - Setup the ChangeLog.md
  - FP_Utility Asmdef
    - FP_Card.cs
    - FP_Notification.cs
    - FP_PassedEvent.cs
    - FP_Theme.cs
    - FP_Timer.cs
    - FP_Utility.cs
    - PriorityQueue.cs
    - All of these are considered utility base classes. This package is a "core" package for a lot of future and existing FuzzPhyte packages.
  - SamplesURP
    - ScriptableObjects generated as examples for FP_Theme and other script files that utilize FP_Utilty.cs as well as FP_Timer.cs
  - Adjusted and added in more classes and custom UnityEvents for the FP_UtilityData.cs file

### 0.1.0 Changed

- None... yet

### 0.1.0 Fixed

- Setup the contents to align with Unity naming conventions

### 0.1.0 Removed

- None... yet

- Exposed `FPAudioWaveformDrawing.DrawColumn` for shared Editor audio envelopes; Audio Combine and Biologging use the same column renderer.
