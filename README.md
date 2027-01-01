# FuzzPhyte Unity Tools

## Utility

Version: **1.3.1**

FP Utility 1.3.1 requires **Unity 6000.7.0f1 or later**. Projects
on earlier Editors should pin their last compatible revision before updating.

### Device clock

Use `FuzzPhyte.Utility.FPDeviceClock.Now` on the Unity main thread for a local DateTimeOffset. `Today` is the local calendar date with unspecified DateTime kind. Keep the offset-bearing value for timestamps. The clock reads UTC each time and caches only the local offset for that UTC minute. This handles daylight saving changes on minute boundaries and does not freeze seconds or dates. Call `FPDeviceClock.Invalidate()` when the app returns from background or receives a timezone change. A managed refresh clears the process TimeZoneInfo cache on the next read.

iOS uses Foundation's [local time zone](https://developer.apple.com/documentation/foundation/nstimezone/local) at the sampled UTC instant. Android uses java.util.TimeZone.getDefault().getOffset with Unix milliseconds. The Editor, desktop and other platforms use managed timezone rules. Invalid offsets or unavailable native calls fall back to managed local time. `Source` identifies the last provider. No permissions, network calls or background polling are needed.

### File metadata

Use `FuzzPhyte.Utility.FPFileMetadata.Read(fileInfo)` with a fresh FileInfo for an app-owned regular file. LastWriteUtcTicks and Length come from one stat call on iOS. Native identifies a successful platform read. Whole Unix seconds match Unity 6000.7 IL2CPP POSIX modification times. Same-size writes within one second can share a stamp. Use a separate integrity check where needed. Other platforms and failed native reads use FileInfo and preserve its normal I/O exceptions.

### Stage timings

Reference `com.fuzzphyte.utility.debugtools` and import `FuzzPhyte.Utility.DebugTools`. Create one `FPStageTimer` per operation and call `Mark("Assets")` after each stage. Call `Finish("Ready")` once, then pass `timer.ToString()` to your logger or read the indexed stages for a UI. Times include any intervening waits. Use constant labels to avoid allocations while recording. Capacity defaults to 32 stages. Extra stages set `Truncated` and still contribute to the total. No global recorder, file writes or automatic logging are involved.

`FPMemoryDebug` starts memory recorders and scans objects only in the Editor. Calls to its Log method are omitted in player builds.

### Saving data

The [FileShare runtime store](Runtime/FileShare/README.md#runtime-file-storage) accepts length-framed streams and returns verified file receipts independently of the Editor inbox.

`FP_SerilizeDeserialize.Serialize<T>` now writes UTF-8 XML using
`DataContractSerializer`. Use the same concrete contract with
`Deserialize<T>`. Null or empty input still returns `default(T)`.
Legacy BinaryFormatter bytes are incompatible. Keep a backup and migrate
existing saves separately before switching formats. Test any custom data
contracts on your target player, especially when using managed stripping.

### Android App Launcher Sample

Import **Android App Launcher** through Package Manager > FP Utility > Samples to launch independently installed Android APKs by package identifier, optionally passing versioned string/JSON data. All implementation and tests are opt-in under [`Samples~/AndroidAppLauncher`](Samples~/AndroidAppLauncher/README.md); core assemblies remain platform-agnostic. The sample does not install APKs or modify manifests. See its README for package visibility, Activity lifecycle limits, examples, and device validation steps. Native calls only run in Android players.

FP_Utility is designed and built to be a simple set of base classes to be used in almost all future FuzzPhyte packages. There is an element of Scriptable Object and an element of just simple input/output functions as well as some core scripts timed to timers etc. There are a lot of static functions to help with file management and Unity Editor management. Please see the FP_UtilityData class as well as the FP_Utility_Editor class for a lot of these functions/enums/structs etc.

Unity editor object identity uses `EntityId` on Unity 6.3 and newer. `FP_Utility_Editor.GetEntityIdFromGUID` and `ReturnGUIDFromEntityId` provide GUID conversion without deprecated instance-ID APIs; the previous integer helpers remain as obsolete compatibility wrappers.

### Package Startup Options

Under **FuzzPhyte > Utility > Package Messages**:

- **Show Startup Messages** controls only the welcome popup.
- **Auto Update FP_Utility**, directly below it, controls the background FP Utility package update request and is **off by default**. Enable it to run once after the project finishes loading on the next Editor session, when FP Utility is loaded through Package Manager. Changing the toggle does not immediately run an update.

These independent preferences are saved per user in Unity EditorPrefs and apply across projects on that machine. Manual **FuzzPhyte > Utility > Update Packages** remains available regardless of the automatic-update setting.

### Label Display Sample

Import **Label Display Sample** from the FP Utility package's Samples section in
Unity Package Manager, then open `Scenes/LabelDisplaySample.unity` in the imported
sample folder. The sample includes dialogue JSON, images, fonts, themes, prefabs,
and the `Label_Test` component with its **Spawn Label** context-menu action.

The sample is distributed under `Samples~/LabelDisplaySample` so Unity imports
it only when requested. Its sample assembly references the reusable LabelDisplay
and Utility runtime assemblies. Runtime LabelDisplay code remains under
`Runtime/Design/LabelDisplay/Runtime`; `LabelJsonLine.cs` contains the related JSON
data types `LabelJsonCollection`, `LabelJson`, and `LabelJsonLine`.

### Animation Binding Rename

Open **FuzzPhyte > Utility > Animation > Binding Rename**, assign an AnimationClip
and select one property from the searchable list. For a blendshape, enter the new
shape name (for example, `blendShape1.jawForward`); the tool retains Unity's
`blendShape.` prefix. Other curve types expose their full property name.

**Rename in Original (Undo)** updates and saves an editable standalone `.anim`
while preserving its GUID and references. **Save Renamed Copy…** creates a new
`.anim` without changing the source; use this for FBX/imported or read-only clips.
Copies never overwrite existing assets. The renderer/object path, component type,
curve keys/tangents/weights, other curves, events and clip settings are retained.
Float, discrete and object-reference bindings are supported. Existing properties
at the same path/type cannot be overwritten, and stale selections must be refreshed.

This changes the animation's binding, not the model's blendshape name. The model
must expose the corrected name for the animation to drive it. Use the separate
BlendShape Rename tool when the mesh itself also needs renaming.

### BlendShape Rename

Open **FuzzPhyte > Utility > Mesh > BlendShape Rename** and assign an imported
`.fbx` model (or choose it in the Project window and use **Use Selection**).
The left panel lists every FBX blendshape channel, with its mesh/deformer context.
Select the round toggle beside each name to edit; multiple names can be selected.
Drag the divider beneath the blendshape list to resize its height, or click the
**Blendshapes** header to collapse/expand it. Both choices persist across reloads.
Use **Save Renamed FBX Copy…** to create a new `.fbx` inside `Assets`.
The original file is never overwritten, and existing output files are rejected.

The right panel previews the whole shaded model, with perspective/orthographic
views, shared orbit/snap controls, camera-relative lighting, and **Frame Whole
Model**. The preview material section lists the renderer, slot and original
material from the FBX. Choose **All Slots** for one material across the model or
**Individual Slots** to override selected slots independently, including slots
sharing the same source material. Empty overrides use the original material.
**Reset Material Overrides** clears both modes. Individual choices survive
preview rebuilds/reloads for matching slots and clear when selecting another
source. All overrides affect only the preview, not the FBX copy or source assets.

The tool edits channel names in binary FBX 7.0–7.7 or UTF-8 ASCII FBX 7.x directly;
it does not reconstruct/export Unity meshes and requires no FBX exporter package.
All other source data stays unchanged, apart from binary lengths/offsets required
by different-length names. Unity copies importer settings and creates a new asset
GUID. Blank, duplicate names within a deformer, unsupported files, stale source
data and overwrites are reported in the window. Names cannot contain colons,
quotes, backslashes, line breaks or surrounding spaces.

FBX animation connections retain their IDs. External Unity animation clips,
scripts and other assets referring to old blendshape names are not rewritten.
External texture files are not copied or embedded; the material override affects
only the preview. Reload the FBX after changing it outside this window.

### Look At Lock Axis

`FP_LookAtLockAxis` uses `_zeroOutAxis` values of 1 (enabled) or 0 (locked).
Assign **Target Aligned** to the target Transform and choose **Target Mode**.
For a character facing local +Z, enable **Use Positive Z Forward** so its face
points toward the marker in Target Position mode. Rotating the marker has no
effect in that mode; moving it changes the look direction. The option defaults
off to preserve existing -Z models and does not change Z-only +Y pointers.
**Target Position** (default, including existing components) looks toward its world
position; **Target Direction** aims along its local +Z/forward direction regardless
of its position. Both modes use the same axis constraints and driven aiming axis
(-Z by default, +Z when enabled, or +Y for Z-only). Enable `loop` and `PlayOnStart` for automatic continuous tracking;
**Target Object** is the object to rotate and defaults to this component's Transform during setup.
Axes are relative to the world-space starting pose captured by `SetupMotion`,
including any initial parent rotation; they do not follow later parent changes.
This replaces the previous world Euler-component locking behavior for tilted objects.
X-only and Y-only track local -Z around the enabled axis through a full circle.
Z-only tracks local +Y, suitable for a planar pointer: rolling around Z cannot
steer the forward axis. Two enabled axes track local -Z using a two-axis gimbal
(XY: Y then X; XZ: Z then X; YZ: Z then Y). All three enabled axes track local
-Z using the previous up direction to avoid world-up pole flips. All axes locked
retain the starting pose. Coincident targets and single-axis targets along the
rotation axis retain the last rotation because the desired angle is undefined.
Two-axis gimbals still have poles where the outer angle is undefined; full
directional coverage does not guarantee a unique roll or a smooth path for
arbitrary target jumps. Set `loop` for continuous tracking.

### Runtime Articulation Grab Motion

`FP_ArticulationGrabMotion` connects a tracked world-space pose to an
`ArticulationBody` through a temporary `ConfigurableJoint` on a kinematic
Rigidbody anchor. It does not parent or directly move the articulated link.

Typical luggage hierarchy:

```text
SuitcaseRoot (movable ArticulationBody)
└── TelescopeSlider (Prismatic ArticulationBody)
    └── HandleGrip
        └── GrabPoint
```

Assign the telescope link as `Connected Body`, the physical point under the
handle as `Grab Point`, and the tracked hand or controller attach pose as
`Follow Target`. Enable inherited `Play On Start` for a persistent attachment,
or call `BeginGrab(Transform)` and `ReleaseGrab()` from an XR-specific binder.

Enable `Snap Grab Point To Follow Target On Start` to teleport the articulation
root once, aligning the physical grip to the tracked pose before the joint is
created. This removes the initial gap without pulling the suitcase across it;
normal physics-driven following resumes immediately after connection.

The component exposes C# actions and Inspector events for connection, release,
joint break, maximum tracking error, configuration failure, and state changes.
Use `Locked` constraint mode for an exact prototype grip. Use `Compliant` mode
to tune position/rotation spring, damping, and maximum force for a safer physical
VR grip. Do not place a `Rigidbody` or a transform-following grab component on
the visual handle.

In **Compliant** mode, edit **Linear Drive** for all three translation axes
and **Angular Drive** for Slerp when tracking rotation. Recommended starting
values for spring, damper and maximum force are 1200, 120 and 1000 for linear
motion and 800, 80 and 500 for rotation. Both default to acceleration off.

## Runtime Debug Tools

Add `FP_VERBOSE_DIAGNOSTICS` to **Player Settings > Scripting Define Symbols**
for the active build profile to log completed timers, graph data replacement,
dialogue events and analytics initialization in the corresponding FP packages.
Remove the symbol to omit these traces. Warning and error paths remain active.

### Runtime Debug Draw

Runtime Debug Draw is an editor-only runtime visualization helper for drawing gizmo-like marks into scene and game cameras while working in the Unity Editor. It is intended for quick gameplay debugging where another system owns the state and only needs a lightweight way to show what is happening in the world.

The runtime API lives in `FuzzPhyte.Utility.DebugTools.FPRuntimeDebugDraw`. Calls are build-safe no-ops outside the Unity Editor, so gameplay scripts can call the debug methods without wrapping every call in `#if UNITY_EDITOR`.

#### Runtime Debug Draw - How To Use It

1. Add calls from the script that already knows the current debug state, such as a selection manager, event manager, character controller, or click handler.
2. Call the draw methods each frame for persistent state such as a selected actor, active target, or navigation link.
3. Pass a `duration` when a mark should remain visible for a short time, such as a click marker or one-shot event.
4. Use `depthTest` to choose whether the visual should obey scene depth or draw over the scene like an always-visible handle.

Example selected-character command debug:

```csharp
using FuzzPhyte.Utility.DebugTools;
using UnityEngine;

public class CharacterOrderDebug : MonoBehaviour
{
    [SerializeField] private Transform selectedCharacter;
    [SerializeField] private Vector3 targetPoint;

    private void LateUpdate()
    {
        if (selectedCharacter == null)
        {
            return;
        }

        FPRuntimeDebugDraw.DrawSelectionMarker(selectedCharacter.position, 0.75f, Color.cyan);
        FPRuntimeDebugDraw.DrawTargetMarker(targetPoint, 0.35f, Color.yellow);
        FPRuntimeDebugDraw.DrawLink(selectedCharacter.position, targetPoint, Color.yellow);
    }
}
```

#### Runtime Debug Draw - Available Visuals

* `DrawLine` and `DrawRay` draw simple world-space links.
* `DrawCameraRelativeRay` draws a ray whose length adapts per rendering camera, similar to handle sizing.
* `DrawPoint` draws a camera-facing point quad and can scale relative to the active camera.
* `DrawWireCircle`, `DrawWireSphere`, `DrawWireBox`, `DrawBounds`, and `DrawPlane` cover common gizmo-style shapes.
* `DrawSelectionMarker` draws a quick selected-object visual.
* `DrawTargetMarker` and `DrawClickMarker` draw destination or click feedback marks.
* `DrawLink` draws a connection line with optional endpoint points.
* `DrawMeshEdges`, `DrawMeshVertices`, and `DrawMeshNormals` provide mesh inspection helpers for runtime debugging.

#### Runtime Debug Draw - Notes

* Runtime Debug Draw does not own selection, click, event, or character state. The calling system decides when a visual should be drawn.
* The renderer batches line primitives and camera-facing point primitives by depth mode to keep a few hundred debug marks lightweight.
* The system uses only `UnityEngine` APIs and does not require URP renderer features, TMP, Input System, or ECS.
* ECS is not required for typical debug overlay use. If debug data already lives in Entities or tens of thousands of markers need to be visualized every frame, an ECS or buffer-backed adapter can be layered on later without changing normal caller code.

### Runtime Mesh Debug Overlay

`FPRuntimeMeshDebugOverlay` is a drop-in component for visualizing a `MeshFilter` or assigned mesh during editor Play Mode. It uses Runtime Debug Draw to show mesh edges, vertices, normals, and bounds in the camera.

#### Runtime Mesh Debug Overlay - How To Use It

1. Add `FPRuntimeMeshDebugOverlay` to a GameObject with a `MeshFilter`, or assign an `Override Mesh`.
2. Enable the overlays you need: `Draw Edges`, `Draw Vertices`, `Draw Normals`, or `Draw Bounds`.
3. Use the camera-relative vertex and normal settings to keep debug marks readable as the camera moves or switches between perspective and orthographic modes.
4. Toggle `Depth Test` depending on whether the debug overlay should sit inside the scene depth or draw over it.

### URP Dithered Surface Materials

`Runtime/Design/FP_Dither` provides character and organic URP Lit Shader Graphs using shared UV-space Bayer dithering before lighting, plus a foliage variant that preserves ordinary texture-alpha cutouts. Strength, color steps, ordered-dither amount, bias and a constant mask are material controls; no Renderer Feature or dither texture is required. Includes comparison materials, a synthetic static/skinned test scene, and GPU/Edit Mode checks. Desktop validation includes a supplied tree across four LODs; representative character, headset stability and target-device performance remain pending. See [FP Dither setup and validation](Runtime/Design/FP_Dither/README.md).

The material **Pattern** dropdown also offers texture-free Squares, Dots, Lines, Plus, Diamond and five-point Star modes, with rotation, plus proportions and derivative-based edge/distance filtering. Existing materials default to Bayer. `Examples/Shapes/FP_DitherShapes.unity` provides a labeled seven-pattern comparison. The separate lighting shader adds a calibrated custom-stamp texture mode and lightning-bolt example in `Examples/Stamps/FP_DitherStamps.unity`.

The opt-in **FP_DitherLightingLit** shader adds independent per-material albedo, diffuse-light and received-shadow dithering. Standard URP and stylized objects share normal lights and cast silhouettes; the receiver chooses the shadow style. `Examples/Lighting/FP_DitherLighting.unity` demonstrates all four lighting/shadow combinations. See the dither README for pipeline prerequisites, desktop tests and unresolved XR/orthographic screen-space-shadow validation.

See [XR platform support](Runtime/Design/FP_Dither/XR_PLATFORM_SUPPORT.md) for Vision Pro Unity/Metal versus PolySpatial/RealityKit, Meta Quest / 2027 VR Glasses planning, shadow configuration and the remaining validation queue. After the first custom-stamp slice, 164/164 package Editor tests pass; no headset compatibility or performance certification is implied.

Separate opaque/cutout [PolySpatial surface candidates](Runtime/Design/FP_Dither/POLYSPATIAL_IMPLEMENTATION.md) now preserve the seven procedural albedo patterns using a restricted float-only function. Their desktop comparison and regressions bring the suite to 176/176 passing tests. MaterialX export and native visionOS rendering remain pending in a PolySpatial-enabled host project.

### Runtime URP Mesh View Render Features

The render features under `Runtime/Design/FP_MeshView/URP` are the build-capable URP path for cutaway rendering, mesh inspection, measurement marks, and world grids. They are separate from the editor-only Runtime Debug Draw system above. The current implementations use URP Render Graph APIs and are intended for the Unity and URP versions declared by this package.

Each effect has up to three cooperating parts:

* A `ScriptableRendererFeature` on the URP Renderer Data asset decides when and where to draw.
* A scene component supplies the active runtime state.
* A matching material supplies the shader used by the scene renderer or custom pass.

#### One-Time URP Renderer and Camera Setup

1. In a project that uses URP, select the Universal Renderer Data asset referenced by the active URP Pipeline Asset. This is the Renderer asset, not the Pipeline Asset itself.
2. Use `Add Renderer Feature` to add only the features the application needs. The source renderer features are in `Runtime/Design/FP_MeshView/URP`.
3. Use these default pass events unless the project has a deliberate custom render order:

| Renderer feature | Default pass event | Runtime provider |
| --- | --- | --- |
| `FPRuntimeCutawayGeometryFeature` | `BeforeRenderingOpaques` | `FPRuntimeCutawayVolume` |
| `FPRuntimeCutawayRevealFeature` | `AfterRenderingTransparents` | `FPRuntimeCutawayVolume` |
| `FPRuntimeMeshViewerFeature` | `AfterRenderingOpaques` | `FPRuntimeMeshViewer` |
| `FPRuntimeGridFeature` | `AfterRenderingSkybox` | One or more `FPRuntimeGridPlane` components |
| `FPRuntimeMeasurementFeature` | `AfterRenderingTransparents` | `FPRuntimeMeasurementOverlay` |

4. Confirm that the runtime Camera uses that Renderer Data. Either make its Pipeline Asset renderer the default, or select the matching renderer under the Camera's URP `Rendering > Renderer` setting.
5. For layer-filtered cutaway passes, include the selected target layers in the Camera `Culling Mask` as well as in the renderer feature's layer mask.
6. `FPRuntimeMeshViewerFeature`, `FPRuntimeGridFeature`, and `FPRuntimeMeasurementFeature` expose `Draw In Scene View`. Leave it disabled for Game-camera-only output or enable it for authoring previews. The cutaway features currently run for every camera that uses their Renderer Data and has a matching active volume.
7. For FPRuntimeGridFeature: confirm that the URP render feature renders 'After Rendering Skybox'

No special projection, field of view, or post-processing setting is required; perspective and orthographic Game cameras use the same feature setup. These features use the active camera depth attachment for normal depth testing but do not sample the URP Opaque Texture or Depth Texture, so those Pipeline Asset copies do not need to be enabled solely for these effects. With camera stacking, add the features only to the renderer or renderers that should draw the effect; using the same configured renderer on multiple cameras can draw it more than once.

Do not edit a Renderer Data asset or material inside an immutable UPM `PackageCache`. Create project-owned Renderer Data and materials under `Assets`, or import one of the package samples through Package Manager and edit the imported copies. The `URP Profiles` sample contains example mesh-viewer, grid, and measurement feature configuration, but material and scene-component assignment is still required.

#### Runtime Cutaway Geometry

`FPRuntimeCutawayGeometryFeature` does not replace an object's material. It sets the global cutaway values and redraws opaque renderers on `Target Layers` using their existing `UniversalForward` or `SRPDefaultUnlit` pass. A target material must therefore read `_VolumeCenter`, `_SphereRadius`, `_BoxExtents`, and `_UseSphere`; an ordinary URP Lit material will be redrawn but will not cut away.

Setup:

1. Create a dedicated layer for the geometry to be clipped, assign the target renderers to it, and select that layer in the feature's `Target Layers` field. Also include it in the Camera `Culling Mask`.
2. Create or copy a material that uses one of the cutaway shaders under `Runtime/Design/FP_MeshView`, then assign it to each target renderer:
   * `CutawayWall_SG_URP.shadergraph` is the full surface option. Enable its `Cutaway Enabled` material property and configure the base texture/color, edge color/thickness, cross-fill color/thickness, smoothness, and related surface properties. Its volume properties are declared globally and are driven by `FPRuntimeCutawayVolume`.
   * `FuzzPhyte/CutawayWallURP` is a minimal textured, unlit cutaway using `Texture` and `Color`.
   * `FuzzPhyte/VolumetricCutawayClipURP` is a minimal flat-color clip shader using `Base Color`.
3. Add one enabled `FPRuntimeCutawayVolume` to the scene. Its Transform position is the world-space cutaway center.
4. For a spherical cutaway, enable `Use Sphere` and set `Sphere Radius`. For a box, disable `Use Sphere` and set `Box Extents`; these are half-extents, so `(1, 2, 3)` produces a box that is `2 x 4 x 6` world units.
5. Move the volume or change its public fields at runtime to animate the cutaway. `Use Gizmo` affects only the editor gizmo.

The current box calculation is world-axis-aligned: the volume Transform's rotation and scale are not read. Change `Box Extents` to resize it. The system also has one static `FPRuntimeCutawayVolume.Active`, so keep only one enabled cutaway volume at a time; the most recently enabled instance becomes active.

`FuzzPhyte/VolumetricCutawayDepthURP` and `CutawayDepthBufURP.mat` are depth-only cutaway assets. The geometry feature does not select or inject that material, so they are not required for the standard setup and only take effect when a project deliberately assigns or draws them in an additional depth workflow.

#### Optional Cutaway Reveal Pass

`FPRuntimeCutawayRevealFeature` redraws every renderer on `Reveal Layer` with one override material, but keeps only the fragments inside the active cutaway volume. This is useful for tinting internal geometry or objects exposed by the hole.

1. Add `FPRuntimeCutawayRevealFeature` to the same Renderer Data.
2. Create a project-owned material using `FuzzPhyte/VolumetricCutawayReveal`, or copy `ClipReveal.mat`, and assign it as `Reveal Material`.
3. Put the geometry to reveal on a dedicated layer and select it as `Reveal Layer`. Include that layer in the Camera `Culling Mask`.
4. Set `Reveal Color` on the material. The pass writes only fragments inside the active sphere or box.

The reveal shader currently uses `ZTest Always`, `Cull Off`, and `ZWrite Off`. It does not declare standard alpha blending, so the `Reveal Color` alpha should not be treated as conventional transparency. The feature is optional and the packaged `FP_Inventory_Utility_URP_Renderer` currently stores its reveal entry inactive; enable and reassign it in a project-owned Renderer Data asset before relying on it.

#### Runtime Mesh Viewer

`FPRuntimeMeshViewerFeature` overlays selected renderers without replacing their normal surface materials.

1. Add the feature to the Renderer Data, normally at `AfterRenderingOpaques`.
2. Create project-owned materials with these package shaders:
   * Wireframe: `FuzzPhyte/WireframeBarycentricURP`
   * Vertices: `FuzzPhyte/VertexDotsURP`
   * Normals: `FuzzPhyte/NormalLineURP`
3. Add one enabled `FPRuntimeMeshViewer` to a scene controller and assign the materials to `Wireframe Mat`, `Vertex Mat`, and `Normals Mat`.
4. Assign initial `Target Renderers` in the Inspector or call `SetMeshModeType` with a renderer collection at runtime. Targets can be `MeshRenderer` components with a `MeshFilter` or `SkinnedMeshRenderer` components.
5. Select `Vertices`, `Wireframe`, `Wireframe And Vertices`, or `Normals`. Use `Default` to stop the overlay and release its generated caches.

Example runtime selection:

```csharp
using FuzzPhyte.Utility;
using UnityEngine;

public sealed class MeshInspectionExample : MonoBehaviour
{
    [SerializeField] private FPRuntimeMeshViewer viewer;
    [SerializeField] private Renderer[] selection;

    public void ShowWireframeAndVertices()
    {
        viewer.SetMeshModeType(MeshViewMode.WireframeAndVertices, selection);
        viewer.UpdateVertexSizing(0.01f);
    }

    public void ClearOverlay()
    {
        viewer.SetMeshModeType(MeshViewMode.Default);
    }
}
```

`Max Triangle Cap` limits the expanded barycentric wireframe mesh; when a source exceeds the cap, its wireframe is skipped and an error is logged. Vertex and normal buffers are built from the source mesh. A `SkinnedMeshRenderer` uses `sharedMesh`, not a per-frame baked deformed pose. The three surface modes (`Surface World Normals`, `Surface UV0`, and `Surface Vertex Color`) all draw pass 0 of the same assigned `Surface Debug Mat`; the feature does not currently change a keyword or property to distinguish those modes, so use a material already configured for the visualization you want. The normals draw also currently selects shader pass 0, so the `Always On Top` material toggle does not switch it to the shader's second pass.

Only one enabled `FPRuntimeMeshViewer` is supported because the feature reads `FPRuntimeMeshViewer.Active`.

#### Runtime World Grid

1. Add `FPRuntimeGridFeature` to the Renderer Data.
2. Create a material using `FuzzPhyte/GridPlaneURP` and assign it to the feature's `Grid Material` field.
3. Add `FPRuntimeGridPlane` to each scene Transform that should host a grid. Position and rotate the Transform to place the plane; `Extents World.x` and `.y` control the generated quad's local X and Z size.
4. Set minor/major colors, opacity, line thickness, units, and spacing. Enable `Use Major Spacing` to specify the major interval directly; otherwise every tenth minor line is major.
5. Toggle `Is Enabled` without disabling the component when a grid should remain registered but temporarily hidden.

The component converts the selected unit to meters for the shader. If code changes `Units`, `Spacing In Units`, `Major Spacing In Units`, `Use Major Spacing`, or `Custom Meters Per Unit` after `Awake`, call `RecalculateWorldSpacing()` afterward. Multiple enabled grid planes are supported. Their appearance fields supply per-draw property blocks, so use the component fields as the per-grid source of truth; the shared material remains unchanged.

The grid shader is transparent, writes no depth, and uses `ZTest LEqual`; it is hidden by nearer scene geometry. Change the feature to `AfterRenderingTransparents` only when the desired composition requires the grid to be submitted after other transparent objects.

`FPRuntimeGridPlane` registers in Edit Mode as well as Play Mode. `SetCameraScope(camera, onlySceneView)` restricts an owned grid to one camera; losing that camera does not make the grid global. Preview and reflection cameras are excluded. The renderer snapshots transforms and per-grid `MaterialPropertyBlock` values during Render Graph recording, so multiple grids do not overwrite one another's appearance or modify the shared material.

Editor tools can own an `FPSceneViewGrid` ScriptableObject, call `Configure(camera, origin, rotation, extents, spacingMetres)`, and destroy it when finished. It creates a hidden grid in an owned preview scene, releases resources on camera loss, reload, and Play Mode transition, and reports renderer setup through `GetStatus()`. It requires an already configured grid feature on the active URP default renderer; it does not edit renderer assets. FP_Parametric uses this optional bridge for its active sketch-plane backdrop and shared dimension-snap spacing.

#### Runtime Measurement Overlay

1. Add `FPRuntimeMeasurementFeature` to the Renderer Data, normally at `AfterRenderingTransparents`.
2. Create one material using `FuzzPhyte/MeasurementDotsURP` and another using `FuzzPhyte/MeasurementLineURP`.
3. Add one enabled `FPRuntimeMeasurementOverlay` to a scene controller and assign those materials as `Point Mat` and `Line Mat`.
4. Set point size/color/opacity and line world width/color/opacity on the component.
5. Call `SetMeasurement` with two world-space points to show the overlay, and call `ClearMeasurement` to hide it.

```csharp
using FuzzPhyte.Utility;
using UnityEngine;

public sealed class MeasurementExample : MonoBehaviour
{
    [SerializeField] private FPRuntimeMeasurementOverlay overlay;

    public void Show(Vector3 start, Vector3 end)
    {
        overlay.SetMeasurement(start, end, true, UnitOfMeasure.Meter);
    }

    public void Clear()
    {
        overlay.ClearMeasurement();
    }
}
```

The measurement shaders use `ZTest Always`, so the points and line remain visible through scene geometry. `Units` is stored as measurement metadata only; this renderer does not convert the endpoints or draw a numeric label. Only one enabled measurement overlay is supported because the feature reads `FPRuntimeMeasurementOverlay.Active`.

#### Runtime URP Troubleshooting

* Nothing draws: confirm the active Camera is using the Renderer Data that contains the feature, the feature is enabled, and its matching scene component is enabled.
* Cutaway volume moves but the wall remains whole: the wall must use a cutaway-aware material; the geometry feature does not override an ordinary Lit material.
* A layer-filtered pass is empty: the object's layer must be selected by both the renderer feature and the Camera `Culling Mask`.
* Mesh-view mode is active but one overlay is missing: confirm the matching material field is assigned and that the target exposes a readable runtime mesh through `MeshFilter.sharedMesh` or `SkinnedMeshRenderer.sharedMesh`.
* Game view works but Scene view does not: enable `Draw In Scene View` for the mesh viewer, grid, or measurement feature. Cutaway features do not expose that filter.
* An effect appears twice: check camera stacking and ensure it is not configured on multiple Renderer Data assets used during the same frame.

## Internal Utility Tools

### Music Composer and layered playback

Use `FP_MusicManager` and `FP_MusicTrack` for one finished track at a time, random selection, and A/B fades. Existing components and track assets require no migration. Use `FPMusicPlayer` with an `FPMusicComposition` for simultaneous looping instrumental parts. The players own separate sources and can share a scene. Route each player to its intended mixer group and avoid starting both scores for the same musical cue.

Open **FuzzPhyte / Utility / Audio / Music Composer**.

1. In **Suno brief**, describe one original instrumental, its instruments, BPM and meter. Copy the editable prompt into Suno or choose **Prepare job and copy request** and paste into Codex with Suno connected. The local request is under `UserSettings/FPMusic/<job ID>`. Reopen a saved ID to recover the handoff. Review costs in the connected client. The Editor performs no authentication, network requests or billing. Keep the source and split IDs there to avoid duplicate generation.
2. Use one stem take of the same performance. Export all stems from the same time origin. Keep the master mix out of the stem folder. Use **Import job WAVs**, **Import WAV folder** or drag project clips onto **Stems & loop**. Folder import creates new PCM copies in a selected Assets folder. Editing the sources is unnecessary.
3. Select **Analyze waveforms**. Each lane shows the first signal above −60 dB. Click a waveform to set a shared start or enter the downbeat in seconds. Set beats per bar and bars. Use the measured tempo. **Fit BPM** fits the remaining duration, with no time stretching. Listen across the seam. Edge fades soften both ends without changing frame count. Use aligned, decompressed mono or stereo clips of equal rate and frame count.
4. Order and name the layers. **Bake new composition** writes new 16-bit PCM WAVs and an asset with three starter states. Keep the originals for revisions. The first row starts alone, then more layers enter. The mix controls affect audition and saved states. Baking always retains the individual parts. Keep layer order stable after saving states because gains follow layer order.
5. Use **Layer mixer** to solo, mute or adjust levels. Press **Play current mix** after edits. The offline preview reduces clipping and bypasses runtime mixer processing. Save the desired mix under a new milestone name. In **Milestones**, change levels, set the initial state, pick the transition boundary and fade in beats, or audition a pair. A transition preview covers up to two loops. Save project assets after edits.
6. **Add player to scene** creates a player with Undo. Assign its **Output** to a music mixer group. A layer's optional Output overrides the player group. Play On Start starts the assigned composition. Each loop layer needs a preloaded clip, including silent layers. Profile memory and voice count on the target device.

```csharp
// FuzzPhyte.Utility.Audio.FPMusicPlayer player
player.PlayComposition(score);
player.SetState("Explore");
player.BeginDialogue();
player.SetState("Discovery");
player.EndDialogue();
player.DisableLayer("Drums");
player.SetIntensity(0.6f);
player.PlayStinger(accent);
player.QueueNext(nextScore);
```

The DSP clock schedules synchronized starts and whole-loop section changes. Volume envelopes update each frame on DSP time. A new target replaces the pending target for the affected layer. Use `EnableLayer`, `DisableLayer`, `SetLayerVolume`, `SetIntensity`, `SetState`, `Pause`, `Resume` and `Stop` as needed. The initial pre-roll is 200 ms. Queue sections during playback. A stinger uses the player's output and layer boundary. `OnStateChanged` reports the start of the new mix, before the fade finishes.

Use UnityEvents or Timeline Signal Receivers for the single-argument and parameterless controls. `BeginDialogue` eases toward each layer's Dialogue Level over **Duck Seconds** (0.45 s by default). `BeginListening` suppresses the entire score over **Listening Mute Seconds** (0.08 s). Pair them with `EndDialogue` and `EndListening`. Both return over **Release Seconds** (0.6 s). The two flags are independent and persist across explicit Stop/Play until cleared or disabled. Coordinate multiple speech producers through one owner. No networking or Suno account is required at runtime.

The **FP Music Example** sample contains *Tidal Lanterns*, a four-layer rehearsal scene. **TellVR Music** includes French and Spanish instrumentals, a director prefab, a rehearsal scene and the [TellVR agent handoff](Samples~/TellVRMusic/TellVR-Music-Handoff.md).

### ElevenLabs Text to Speech

ElevenLabs Text to Speech is an editor-only translation and audio generation window. It treats every job as one shared request list, whether that list contains one item or fifty. It loads the voices available to an ElevenLabs account, uses the OpenAI Responses API to translate between English, Spanish, and French, and saves the original and translated speech as Unity AudioClip assets. It uses Unity's built-in HTTP APIs and does not require either provider's SDK.

Open the tool from `FuzzPhyte/Utility/Audio/ElevenLabs Text to Speech`.

#### ElevenLabs Text to Speech - How To Use It

1. Open `FuzzPhyte/Utility/Editor/Testing/Keys Manager`. Save the ElevenLabs API key plus the OpenAI API key, organization ID, and project ID.
2. Open the ElevenLabs Text to Speech window. The tool requests all voices available to the ElevenLabs account; use `Refresh Voices` whenever the account's voice list changes.
3. Select a voice and confirm the ElevenLabs model ID. The default is `eleven_v3`.
4. Choose the original and target languages and confirm the OpenAI model ID. The default translation model is `gpt-4o-mini`.
5. Add requests manually or click `Load Markdown`. Markdown imports append to existing rows, apply the file's Person as Voice Name, apply its Translation Model language pair, and create one row for every bullet under `Language` and optional `Color` headings.
6. Click `Prepare Translations (Dry Run)`, review the manifest, set sufficient request and character limits and prepare again if needed, then authorize and execute it. Review each returned translation. The tool fills every Base File Name from the English form: English source text is used directly, an English target uses the returned translation, and a language pair without English makes an additional English translation request for naming. Changing a row's original text or the shared language pair invalidates its translation.
7. Confirm the editable Voice Name suffix and choose an existing folder inside the project's `Assets` folder.
8. Optionally enable `Generate FP_Vocab`. The additional `Level Introduced`, `CEFR Level`, and `Vocab Category` controls appear only while this option is enabled. This optional integration requires FP_Utility EDU to be installed.
9. Click `Prepare Audio (Dry Run)`, review exact text, voice IDs, existing files, and limits, then authorize and execute the prepared manifest. Each paired row needs at most two ElevenLabs requests with the same selected voice and model; saved responses are reused. Select `Speech Only (Original Text)` to send approved dialogue directly without OpenAI or a translation. Normal assets use `{English Base File Name}_{Original or Translation}_{Language}_{Voice Name}.mp3`; Color items use `Color_{English Base File Name}_{Original or Translation}_{Language}_{Voice Name}.mp3`.
10. Use each row's `Clear` or `Remove` control, or use the confirmed `Clear All` action. `Save Markdown` writes the current Person, Translation Model, Language items, and optional Color items back to the supported format.

#### Spending controls and resume

All paid translation and speech routes use `FPElevenLabsGenerationService`. Preparation and status are offline. Limits default to zero and are bound to the reviewed manifest hash together with exact text, model, voice, output paths, and project. Editing these inputs requires a new prepare/approval. Request limits count submitted attempts, including failures; character limits count C# UTF-16 input units (including whitespace). These are workload limits, **not dollar or provider-credit caps**; OpenAI tokens and ElevenLabs billing can differ. The translation payload retains the existing 1,024 output-token limit.

The service reserves each request before sending and atomically saves each response before copying/importing an MP3. A project-wide file lease prevents overlapping window/CLI executions. Approved manifests, responses, and the ledger live in `<UnityProject>/UserSettings/FPElevenLabs`; preserve and back up this local folder with the audio. It contains text and response data, but no API keys. Recover a lost window manifest from `<hash>.manifest.json` and pass it to CLI status/resume. Identical text/model/voice/payload requests reuse the same response even at a new output path. No unique numbered MP3s are generated automatically. Missing or corrupt recorded responses block repurchase.

`Execute / Resume Prepared Manifest` retries local copying/importing from the cache. A provider error or interruption without a saved response becomes `uncertain` and blocks automatic retry. Check provider history before reconciliation; for recovered speech, save the recovered MP3 at the manifest output path and explicitly adopt its SHA-256 as described below. A response saved immediately before interruption is recoverable without another request. Resuming translation restores its saved text. The CLI status lists response/cache state and existing file hashes; `cached` confirms saved response bytes, not a successful Unity import. CLI execution reports success only after imports finish.

Untracked existing clips are reported as `conflict` and are never silently overwritten. To explicitly reuse one through the CLI, copy its reported SHA-256 into that request's `existingSha256`, prepare again, and approve the new manifest. This is your assertion that the existing audio matches the specified text and voice; the tool verifies file integrity, not spoken content. It also allows reconciliation of recovered speech without another paid request. Translation uncertainty requires provider reconciliation outside this tool; there is no automatic paid retry/reset command.

Local replacement failures retry only the same flushed staging file, at most three attempts with 50 ms and 150 ms waits. Persistent failures leave the original destination in place and retain the uniquely named `.tmp` file for diagnosis/recovery; no delete-then-move fallback is used. CLI error reports include the destination, staging path, save operation, attempt count, destination attributes, exception type/HResult, and full local stack. These reports contain local paths but no request bodies or API keys. Review retained files manually; they are not automatically imported or treated as cached responses. A failed save never automatically retries a speech request. Permissions/read-only errors require correcting the underlying filesystem condition; this mitigation does not establish the cause of the reported TellVR incident.

#### Connected Editor CLI

Run `Tools~/elevenlabs.ps1` with an explicit Unity project root. It uses Unity CLI discovery and the installed Pipeline JSON transport, including older Pipeline packages that cannot parse the newer CLI command-line syntax. It does not add a Pipeline assembly or SDK dependency. The public JSON entry points are `FPElevenLabsGenerationCli.Prepare`, `Execute`, `Status`, and `Resume`; synchronous eval hosts use `Start` to write asynchronous completion to a new report file.

Example offline input (`requests.json`), using an already-approved French line and an existing Assets folder:

```json
{
  "maxRequests": 1,
  "maxCharacters": 8,
  "requests": [
    {
      "operation": "speech",
      "text": "Bonjour!",
      "voiceId": "REPLACE_WITH_APPROVED_VOICE_ID",
      "modelId": "eleven_v3",
      "outputAssetPath": "Assets/Bonjour.mp3"
    }
  ]
}
```

```powershell
$project = 'C:/GItHub/FPLibraries/FPLibraries'
& './Tools~/elevenlabs.ps1' prepare -ProjectPath $project -InputPath ./requests.json -OutputPath ./manifest.json
# Review manifest.json and obtain authorization for its exact hash and limits before execute.
& './Tools~/elevenlabs.ps1' execute -ProjectPath $project -InputPath ./manifest.json -OutputPath ./result.json -ApprovedHash '<reviewed hash>'
& './Tools~/elevenlabs.ps1' status -ProjectPath $project -InputPath ./manifest.json -OutputPath ./status.json
& './Tools~/elevenlabs.ps1' resume -ProjectPath $project -InputPath ./manifest.json -OutputPath ./resume-result.json -ApprovedHash '<reviewed hash>'
```

Every output report path must be new. Execute/resume returns after starting; the report stays empty while running, then contains a completed manifest or an `error` object. Check the report and status before resuming after a client disconnect. CLI workflows generate/import audio and return translations; optional FP_Vocab authoring remains in the window. For translation-only input use `operation: "translation"`, `modelId: "gpt-4o-mini"`, `sourceLanguage: "English"`, `targetLanguage: "French"`, and exact `text`; omit audio paths and voice IDs. No speech request is added implicitly.

When `Generate FP_Vocab` is enabled for paired audio, the tool creates one source-language and one target-language FP_Vocab asset beside each generated audio pair. Speech Only does not create vocab pairs. It fills Word, Language, Level Introduced, CEFR Level, Vocab Category, and Word Audio. Each UniqueID is the exact imported MP3 filename, and each asset's Translations list references its counterpart. Resume reuses matching word/audio/reciprocal-reference pairs, preserving their existing metadata; conflicting or incomplete pairs stop vocab creation while retaining the audio. IPA, definitions, semantic maps, and modifier fields remain empty on new assets because the request workflow does not provide authoritative values for them.

The markdown loader accepts this structure (the `Color` section is optional):

```markdown
# Eleven Labs

## Person

* Alex

## Translation Model

* Spanish to English

## Language

* La maleta

## Color

* azul
```

The provider credentials remain in local Unity `EditorPrefs`; they are not written into an asset or included in a build. `EditorPrefs` is not encrypted, so use restricted API keys with only the required permissions and appropriate usage quotas.

### Mesh Surface Painter

Use **FuzzPhyte > Utility > Mesh > Mesh Surface Painter** to group several surfaces on one object and assign one material to the group.

1. Select a scene object with a readable static triangle mesh, MeshFilter and MeshRenderer. Open the window or click **Use Selection**, then **Start Painting**. The target stays locked until you save or cancel. Clicks on empty space or other pickable objects leave your group alone.
2. With **Smart Fill** and **Add** active, click or drag across surfaces in the Scene view. Each pick adds to the cyan group, even across separate parts or material slots. The Scene view shows the target, tool and action icons, and triangle counts.
3. Press **T** in the Scene view or use the toolbar to switch between **Smart Fill** and **Triangle** without losing the group. Hold **Shift** as you start a stroke to reverse Add/Remove or Mask/Unmask. Alt-drag still orbits.
4. Choose the material and click **Save Mesh As and Apply**. Use a new asset name. Only cyan triangles receive the material. Unity Undo restores the previous mesh and material assignments. Saved assets remain on disk.

**Remove** deselects faces. **Mask** removes faces and marks them orange so later strokes cannot add them. Smart Fill stops at the mask. **Unmask** makes faces available again. For example, mask a strip of triangles across a wall before filling one side. **Undo Stroke** rolls back one drag, click or clear. **Clear Selection** keeps masks, and **Clear Mask** keeps the selection. Escape in the Scene view or **Cancel Painting** discards both.

Smart Fill follows shared edges, including edges with exactly matching positions across vertex seams. Each fill stays in the starting submesh and compares triangles to the clicked face (5 degrees by default). Changing **Angle tolerance** adjusts the latest stroke if it used Smart Fill. Gaps and mismatched edge subdivisions can interrupt the fill. Each wall side needs its own triangles. A single double-sided plane has only one surface to assign.

The renderer needs one material slot per submesh. Other objects, source assets and colliders stay unchanged. Leave **Planar UVs** off to preserve existing UVs. Enable it to project UV0 in world units using each pick's face normal. Set **Units per tile** to 2 for one repeat every two Unity units. Projection splits vertices along selection boundaries and between different projection planes, and rebuilds tangents when normals are present.

### Invert Mesh

Invert Mesh is an editor-only authoring tool for creating an inside-out copy of an existing mesh while leaving the source unchanged. It reverses triangle and quad winding, flips vertex normals, corrects tangent handedness, and preserves submeshes, vertex channels, skinning, and blend shapes.

Open the tool from `FuzzPhyte/Utility/Mesh/Invert Mesh`. You can also select a readable Mesh asset in the Project window and use `Assets/FuzzPhyte/Invert Mesh and Save...`.

#### Invert Mesh - How To Use It

1. Select or assign a `Mesh`, `MeshFilter`, `SkinnedMeshRenderer`, component, prefab, or GameObject in the `Object / Mesh` field.
2. Review or change the suggested `{SourceName}_Inverted` output name.
3. Click `Invert and Save Mesh Asset`, then choose an asset location in the project.

The source mesh must be readable. For imported model meshes with Read/Write disabled, enable `Read/Write` in the model importer before using this tool. The saved result is a separate mesh asset; the tool does not replace the source mesh reference on scene or prefab objects.

### Convex Generator

Convex Generator is an editor-only mesh collider helper for creating a simplified convex `MeshCollider` asset from an existing mesh or scene object. It is intended for cases where a visual mesh is too detailed for collision, but a box or capsule collider is too rough.

Open the tool from `FuzzPhyte/Utility/Mesh/Convex Generator`.

#### Convex Generator - How To Use It

1. Select or assign a `GameObject`, `MeshFilter`, `SkinnedMeshRenderer`, component, prefab, or raw `Mesh` in the `Object / Mesh` field.
2. Choose whether `Include Children` should collect meshes below the assigned object. The default is disabled so the selected object is treated directly.
3. Click `Refresh Preview` to build the transparent convex preview around the source mesh.
4. Adjust `Decimated Points`, `Surface Planes`, `Merge Angle`, and `Surface Padding` until the collider shape is as tight and simple as needed.
5. Use the preview window to inspect the transparent generated collider mesh.
6. Click `Generate and Save Mesh` to save the collider mesh asset under the configured output folder.
7. If `Create Collider Child` is enabled, the tool creates a child object under the selected parent or source object with only a convex `MeshCollider` assigned.

#### Convex Generator - Preview Controls

* Left click and drag in the preview to freely orbit the view.
* Use the orbit gizmo's `+X`, `-X`, `+Y`, `-Y`, `+Z`, and `-Z` buttons to snap to cardinal views.
* Drag the `X`, `Y`, or `Z` orbit strips to rotate around a single world axis.
* Scroll over the preview to zoom. The zoom readout is shown in the overlay.
* Use `Projection` to switch between `Perspective` and `Orthographic`.
* Use `Invert Camera Orbit` to flip the preview orbit preference.
* Enable `Show Vertices` and `Show Edges` to inspect the generated mesh topology. Vertices use the shared orange/gold editor color and mesh faces use the shared blue preview color.
* The upper-right orientation triad follows Unity's scene view style and shows the current X/Y/Z view orientation.
* The overlay reports preview vertices, preview triangles, generated-to-source vertex ratio, decimated support points, and `Planes Used` compared to the requested `Surface Planes`.

#### Convex Generator - Settings Notes

* `Decimated Points` controls how many source points are retained as the simplified support set.
* `Surface Planes` controls the maximum number of convex clipping planes. More planes usually gives a tighter shape; fewer planes gives a simpler collider.
* `Merge Angle` merges similar plane directions. A higher value can reduce the actual `Planes Used` below the requested `Surface Planes`.
* `Surface Padding` expands the generated volume. Small values such as `0.001` are usually best for tight collider generation on small assets.
* `Contain Source Mesh` fits surface planes against the original vertices so the generated convex mesh contains the source mesh.
* Generated scene children are collider-only. The geometry asset is saved, but the scene child receives only a convex `MeshCollider`, with no `MeshRenderer`.

### Mesh Slicer

Mesh Slicer is an editor-only tool for cutting a source mesh with an adjustable plane and saving the resulting positive side, negative side, or both pieces. It is intended for authoring custom collision or split mesh assets when the cut needs to be inspected before assets are written.

Open the tool from `FuzzPhyte/Utility/Mesh/Mesh Slicer`.

#### Mesh Slicer - How To Use It

1. Select or assign a `GameObject`, `MeshFilter`, `SkinnedMeshRenderer`, component, prefab, or raw `Mesh` in the `Object / Mesh` field.
2. Choose whether `Include Children` should collect child meshes. The default is disabled.
3. Use `Reference Origin` to frame the preview and plane from either the selected object's pivot or a calculated bounds center.
4. Adjust the source with `Object Adjustment` if the cut should be previewed with an offset, rotation, or scale.
5. Move or rotate the `Slice Plane`, use `XY`, `XZ`, or `YZ` to snap it to a major plane, or click `Frame Plane` to refit it to the current source.
6. Choose `Keep Pieces` to save `Keep Positive`, `Keep Negative`, or `Keep Both`.
7. Click `Refresh Preview` if `Auto Update Preview` is disabled, then click `Generate and Save Slice Meshes` to save the slice result.

#### Mesh Slicer - Preview Controls

* The kept slice is shown in the shared light blue preview color. Removed slice regions are shown in red.
* `Show Source Mesh` can overlay the original source, but is disabled by default to avoid z-fighting with the generated slice preview.
* `Preview Visibility` controls whether the positive side, negative side, or both sides are shown.
* Enable `Show Vertices` and `Show Edges` to inspect slice topology and repaired caps.
* The slice plane draws front and back faces with separate colors and an outline so the plane direction and boundary are visible.
* Drag the plane center to move freely, drag the axis lines to move along an axis, and drag the orbit handles on the plane to rotate it.
* Left click and drag empty preview space to orbit the camera. Scroll over the preview to zoom.
* Use `Projection` to switch between `Perspective` and `Orthographic`, and use `Invert Camera Orbit` to flip the camera orbit preference.
* The upper-right orientation triad follows Unity's scene view style and shows the current X/Y/Z view orientation.

#### Mesh Slicer - Settings Notes

* `Repair Slice Holes` is enabled by default. It attempts to fill closed cut loops so sliced meshes can be saved with capped openings.
* If a cut creates open or ambiguous loops, the preview warning area reports that the holes could not be fully assembled.
* `Keep Pieces` defaults to `Keep Positive`.
* `Auto Update Preview` is enabled by default, but the preview rebuilds only when inputs change or the tool needs a repaint.
* Undo is supported for source changes, camera settings, object adjustment, plane movement, plane rotation, and slice options.

### Remove CS

Remove CS is an editor-only scene cleanup tool that removes attached `MonoBehaviour` scripts while preserving each object's hierarchy, transform, visual components, colliders, lights, cameras, and animation components.

Open the tool from `FuzzPhyte/Utility/Editor/Remove CS`.

1. Add scene objects with the object field, current selection, empty list slots, or drag and drop.
2. Leave `Include Children` enabled to clean each complete hierarchy; inactive children can be included separately.
3. Choose whether to keep `AudioSource` and UI/Text components. Both are kept by default.
4. Review the live removal counts, then click `Clean Listed Objects` and confirm.

UI/Text includes Canvas components, legacy `TextMesh`, Unity UI, and TextMesh Pro. `RectTransform` components always remain so UI layout and orientation are preserved. Missing script entries are also removed. The cleanup is registered as one Unity Undo operation. Project-window prefab assets are skipped; open a prefab in Prefab Mode when its asset hierarchy needs cleanup.

The Target Objects list can be collapsed when working with large batches. Enable `Clean Copies In Another Scene` for a non-destructive workflow: the tool copies only listed objects belonging to the active scene, removes duplicate child selections beneath listed parents, preserves world placement, fully unpacks prefab connections, and cleans only the complete destination hierarchies, including inactive children. The destination can be a newly saved scene with an editable `New Scene Name` and project folder, or an existing scene asset. The complete new-scene asset path is shown before the operation runs. After saving, the tool can either leave the destination open additively and make it active, or close it and highlight the saved scene in the Project window.

### Combine Meshes

Combine Meshes is an editor-only tool for baking multiple source meshes into one combined mesh asset. It is intended for scenes or prefab hierarchies where many separate visual or collider meshes should become a single reusable mesh, especially when generating consolidated `MeshCollider` assets.

Open the tool from `FuzzPhyte/Utility/Mesh/Combine Meshes`.

#### Combine Meshes - How To Use It

1. Assign a `Root Object`, or select a scene object and click `Use Current Selection As Root`.
2. Choose whether to include children and inactive objects.
3. Enable the source types you want to collect: `MeshFilters`, `SkinnedMeshRenderers`, and/or `MeshColliders`.
4. Review `Meshes Found (Preview)` to confirm the tool sees the expected sources.
5. Set the `Combined Mesh Name`.
6. Click `Combine Meshes and Save Asset`, then choose the asset save location in the project.

The generated mesh is baked into the local space of the chosen root object. This means child transforms are applied to the output vertices, so the saved mesh lines up with the root when used as a collider or debug mesh.

#### Combine Meshes - Preview Controls

* The right-side preview shows the combined mesh before saving.
* `Show Source Mesh` can overlay source geometry for comparison.
* Enable `Show Vertices` and `Show Edges` to inspect the combined topology.
* Use `Projection` to switch between `Perspective` and `Orthographic`, and use `Invert Camera Orbit` to flip the camera orbit preference.
* The upper-right orientation triad follows Unity's scene view style and shows the current X/Y/Z view orientation.

#### Combine Meshes - Output Options

* `Add MeshCollider to Root` assigns the saved combined mesh to a `MeshCollider` on the root object.
* `Replace Existing Collider` controls whether an existing root `MeshCollider` is reused. If disabled and a root collider already exists, the tool creates a child object for the new collider.
* `Collider Convex` sets the resulting `MeshCollider.convex` flag.
* `Collider Is Trigger` sets the resulting `MeshCollider.isTrigger` flag.
* `Export Combined OBJ` writes portable OBJ/MTL output. `Preserve Materials And Textures` keeps source material colors and texture files, `Generic White Material` writes geometry with one untextured material, and `Single Albedo Atlas` writes one atlas-backed material for every group.
* `Root Atlas + Group Colors` writes one albedo atlas for the `Root` group while exporting the remaining submesh groups as untextured MTL materials using their source base colors. This is useful for textured terrain with colored canopy, water, or classification groups.

#### Combine Meshes - Source Notes

* `Skip 'EditorOnly' Tagged Objects` excludes any source object tagged `EditorOnly`.
* Mesh colliders are included only when their `sharedMesh` is assigned.
* If a visual mesh source from the same object has already been included, the matching `MeshCollider` source is skipped to avoid duplicate geometry.
* Large combined meshes automatically use 32-bit indices when the estimated vertex count is greater than 65,535.
* The output keeps source submeshes separate, which can be useful for inspection or later processing.

### Runtime OBJ Export

`FPMeshRuntimeObjExporter` provides the player-safe counterpart to the Combine Meshes OBJ workflow. It collects `MeshFilter` hierarchies, optionally bakes `SkinnedMeshRenderer` components, optionally includes non-duplicate `MeshCollider` sources, applies child transforms in root-local space, and keeps supported triangle and quad submeshes separate. No `UnityEditor` API or scene placement is required.

`TryBuildPackage` returns an in-memory ZIP containing the OBJ, an optional MTL, and optional PNG copies of each material's main texture. Materials retain their base color. Texture export uses a GPU readback so non-readable textures can be included, but it consumes additional memory; use `MaximumTextureSize` and leave `ExportTextures` disabled for lightweight WebGL downloads. Imported meshes must still have **Read/Write** enabled because runtime vertex and index access cannot bypass Unity's mesh readability setting. `MaximumVertexCount` can reject oversized exports before the OBJ text and ZIP are allocated.

Pass the result to `FPFileExportUtility.TrySaveOrDownload`. WebGL uses a Blob-backed browser download, iOS presents the system Files export picker, the Unity Editor opens a Save File panel, and Windows standalone opens the native Save As dialog. Cancelling either desktop prompt exits without writing or reporting an export failure. Platforms without a registered prompt implementation write a uniquely named file beneath `Application.persistentDataPath/FP_Exports`. The runtime export contains mesh, submesh, transform, UV, normal, material-color, and optional albedo-texture data; it intentionally does not serialize prefab scripts, audio, animation controllers, colliders as Unity components, or other GameObject behavior.

```csharp
var options = new FPMeshRuntimeObjExportOptions
{
    ExportMaterials = true,
    ExportTextures = false,
    MaximumVertexCount = 500000
};

if (FPMeshRuntimeObjExporter.TryBuildPackage(
        modelRoot,
        options,
        out FPMeshRuntimeObjExportResult package,
        out string buildMessage))
{
    FPFileExportUtility.TrySaveOrDownload(
        package.Data,
        package.FileName,
        package.MimeType,
        out string deliveredLocation,
        out string deliveryMessage);
}
```

### Mesh Generator and FP Heightmap Editor

Mesh Generator is an editor-only tool for building rectangular grid meshes on the XZ plane. The grid can be saved as a mesh asset, created directly in the scene, or connected to an `FPMeshGridData` asset so it can be regenerated later. The related FP Heightmap Editor can inspect, paint, and save heightmap textures that deform those generated grids.

Open the generator from `FuzzPhyte/Utility/Mesh/Mesh Generator`.

Open the heightmap editor from `FuzzPhyte/Utility/Rendering/FP Heightmap Editor`, or from the generator with `Open Heightmap Editor`.

#### Mesh Generator - How To Use It

1. Optionally assign an `FPMeshGridData` asset in the `Data Asset` field.
2. Choose a `Generation Mode`: `Normal Grid`, `GeoTIFF Grid`, or `Sonar Log Grid`.
3. Set the grid `Mesh Name`, `Width`, `Length`, `X Segments`, `Y Segments`, and `Center Pivot`.
4. Optionally assign a heightmap texture and choose `Height Scale`, `Height Offset`, channel, inversion, and X/Y flip settings.
5. Use `Surface Visual` settings to map the heightmap or a separate surface texture onto the generated mesh material while keeping the mesh topology generated from the sampled height data.
6. Adjust height processing options such as remap, edge falloff, and terracing. These processing options apply to standard texture heightmaps; direct GeoTIFF and sonar source modes use their sampled values directly.
7. Set scene output options such as parent, material, `Add MeshCollider`, and preview update behavior.
8. Click `Refresh Preview Mesh` to rebuild the preview, then click `Create Scene Object` to create a live scene mesh, or `Save Mesh Asset` to save the generated mesh to the project.

The generated grid uses UV0 coordinates for heightmap sampling. In `Normal Grid` mode, if no heightmap is assigned, the tool generates a flat grid. If a heightmap is assigned, vertices are displaced on the Y axis using the selected texture channel and processing settings. In GeoTIFF and sonar modes, the selected source data becomes the direct height source while the heightmap editor and surface visual tools remain available as optional grid extensions.

#### Mesh Generator - Generation Modes

The `Generation Mode` stored in `FPMeshGridData.GridSettings` controls which source panels are shown and which direct source flags are active.

* `Normal Grid` shows only the generic mesh grid controls: width, length, segment counts, pivot, optional heightmap deformation, surface visual mapping, and scene output.
* `GeoTIFF Grid` shows GeoTIFF reference, coordinate system, real-scale matching, and GeoTIFF inspection controls.
* `Sonar Log Grid` shows sonar log reference, waterfall/geospatial mosaic options, sonar raster settings, MAVLink placement controls, and sonar inspection controls.
* Switching modes hides unrelated source parameters and synchronizes the stored heightmap source flags so hidden GeoTIFF or sonar values do not affect a normal grid build.

#### Mesh Generator - Preview Controls

* The right-side preview shows the generated grid before it is created in the scene or saved as an asset.
* Use the preview `Display` controls to toggle `Surfaces`, `Edges`, and `Vertices` independently. This makes it possible to inspect the textured surface, mesh wireframe, vertex distribution, or any combination of those views.
* Use `Projection` to switch between `Perspective` and `Orthographic`, and use `Invert Camera Orbit` to flip the camera orbit preference.
* The upper-right orientation triad follows Unity's scene view style and shows the current X/Y/Z view orientation.
* Direct GeoTIFF and sonar source modes are designed for large files, so preview rebuilds are manual. Use `Refresh Preview Mesh` when source settings are ready instead of relying on automatic rebuilds for every field edit.

#### Mesh Generator - Surface Visual Mapping

`Surface Visual` controls how the generated mesh is shaded in the preview and on created scene objects.

* `Map Image To Surface` maps an image onto the generated mesh using the grid's UV0 coordinates.
* `Surface Texture` can override the visual texture without changing the height source. This reference is stored in `FPMeshGridData.HeightmapSettings` when settings are saved to a data asset.
* If `Surface Texture` is empty, the assigned `Heightmap` texture is used as the visual surface texture.
* If a custom material is assigned in `Scene Output`, the generator clones that material for preview/output and assigns the visual texture to common Unity texture properties such as `_BaseMap` and `_MainTex`.
* Surface visual mapping is separate from height sampling. The same image can drive both height and color, or one file can drive height while another is used only for the material.

#### Mesh Generator - GeoTIFF Elevation Mode

`GeoTIFF Grid` mode lets the generator sample a TIFF/GeoTIFF file directly for vertex height instead of using normalized color-channel values from a standard Unity texture.

* If a `Heightmap` texture asset is assigned, its project path is used as the GeoTIFF source path automatically.
* External `.tif` or `.tiff` files can be assigned through the `GeoTIFF File` field when no heightmap asset is assigned.
* The GeoTIFF inspection panel reports raster size, bit depth, compression, layout, NoData value, value range, pixel scale, real-world size, and GDAL scale/offset metadata when available.
* `Coordinate System` supports WGS84 and projected workflows. `Units To Meters` is used for projected coordinate systems when real-world source units need conversion into Unity meters.
* `Match Grid Real Scale` locks the editable grid width and length to the inspected GeoTIFF real-world size so generated mesh dimensions stay in sync with source metadata.
* Direct GeoTIFF height mode applies height as `Y = Height Offset + sample * Height Scale`. If the source is an image/intensity raster instead of a DEM, values may need a much smaller height scale.

#### Mesh Generator - Sonar Log Mode

`Sonar Log Grid` mode lets the generator build a raster from supported sonar log files and use that raster to displace the grid.

* Supported source files include `.svlog` and `.svlz`.
* `Waterfall` mode lays sonar samples out as a forward scan using survey speed, ping rate, range, and ping step settings.
* `Geospatial Mosaic` mode uses MAVLink navigation packets and Omniscan mono profile packets to place samples into a local meter-space mosaic.
* Geospatial controls include `Nav Source`, `Heading Source`, `Overlap Mode`, `Cell Size Meters`, and `Time Offset ms`.
* `LocalPositionNed` is the recommended first navigation source for Unity-local survey meshes. `GlobalPositionInt` is available for GPS-based workflows that will later be aligned with projected raster or GeoTIFF data.
* `Match Grid Log Bounds` locks the grid width and length to the inspected sonar raster bounds.
* The sonar inspection panel reports source data kind, packet/sample counts, MAVLink navigation counts, raster resolution, local bounds, value range, and checksum warnings.
* Omniscan profile logs currently provide acoustic intensity values in dB for the surface height workflow, not guaranteed bathymetric depth. Use `Height Scale` and `Height Offset` to keep intensity surfaces in a useful visual range.

#### FPMeshGridData

`FPMeshGridData` is a ScriptableObject recipe for grid generation. Create one from `Assets/Create/FuzzPhyte/Utility/Design/Mesh Grid Data`.

The asset stores:

* `GridSettings`, including generation mode, mesh name, width, length, segment counts, and pivot mode.
* `HeightmapSettings`, including the heightmap texture, surface texture reference, height scale, offset, channel, inversion, and flips.
* `HeightProcessSettings`, including remap, edge falloff, and terracing.

Use `Load Settings From Data Asset` to pull a recipe into the generator. Use `Save Current Settings To Data Asset` to write the current generator and heightmap settings back into the asset.

When `Create Scene Object` is used with a data asset assigned, the scene object receives an `FPMeshGridInstance`. That instance references the data asset and can regenerate the mesh in edit mode. It also stores preview material, collider preference, and `AutoRegenerateInEditor`.

#### FPMeshGridInstance

`FPMeshGridInstance` is the scene component that turns an `FPMeshGridData` recipe into a mesh. It requires a `MeshFilter` and `MeshRenderer`, and can optionally keep a `MeshCollider` synced with the generated mesh.

Instances can regenerate in several ways:

* Changes to the assigned `FPMeshGridData` trigger regeneration when `AutoRegenerateInEditor` is enabled.
* The component inspector has `Regenerate Mesh` and `Save Mesh Asset` actions.
* The menu item `GameObject/FuzzPhyte/Rendering/Regenerate Selected Mesh Grid` regenerates selected grid instances.
* The heightmap editor can use a selected grid instance as a live preview target while painting a working heightmap copy.

#### FP Heightmap Editor - How It Connects

The FP Heightmap Editor can work with either an `FPMeshGridData` asset or a direct heightmap texture. When opened from the mesh generator, it receives the current data asset and heightmap reference.

Use the heightmap editor to:

* Preview the source texture, grayscale values, or individual red, green, blue, and alpha channels.
* Inspect texture statistics and a histogram for the selected preview mode.
* Create a non-destructive working copy of a heightmap.
* Paint height values with raise, lower, or set brush modes.
* Use brush size, rotation, softness, strength, set value, and optional brush masks.
* Save the working copy as a PNG and assign it back to the `FPMeshGridData` heightmap settings.
* Use `Live Mesh Preview` with an `FPMeshGridInstance` to update the generated grid as brush edits settle.

#### Heightmap Processing Notes

* Heightmaps are sampled through the generated grid's UV0 coordinates.
* `Use Remap` isolates a useful height range before applying displacement.
* `Edge Falloff` can soften edges or create rectangular/radial island-like surfaces.
* `Use Terracing` quantizes height values into stepped levels.
* `Use GPU Working Copy` enables GPU-backed editing and debug views for source, shader source, mask influence, and final influence.
* Brush edits are made on a working copy. The original source texture is not changed until a new PNG is saved.

### FP Video Unwrap

Open `FuzzPhyte/Utility/Video/FP Video Unwrap` to convert external MP4-container
`.lrv`, `.insv`, `.mp4`, or `.mov` videos without entering Play Mode. Browse or drop one
file into the window. An LRV is staged as a temporary `.mp4` copy because Unity's
native decoder rejects the extension; the original stays untouched. The copy
requires free temporary disk space equal to the source size and is removed when
the source/window closes. Source and projected previews sit above an Audio
Combine-style ruler, playhead and export In/Out bookends.

#### Frame one or both 180° cameras

With **Source layout** set to **Dual Fisheye**, choose **Projection → Lens
processing**. **360°** keeps the original composite workflow. **Camera A** and
**Camera B** use the corresponding physical lens alone. **Both** shows two
synchronized previews with shared controls. Each camera has its own forward
axis, so identical angles point in different physical directions. No BIN is
needed for the viewer, MP4 or EXR.

1. Load the source and apply the recording's factory calibration when available.
   Choose a lens. A new default 2048 × 1024 panorama switches to a 1920 × 1080
   perspective view. Existing perspective dimensions are retained.
2. Drag to aim or enter local pitch, yaw and roll. Scroll over the preview or
   enter **Horizontal FOV** in degrees to zoom the exported crop. Smaller angles
   show a tighter view at the same output resolution. **Center** resets rotation.
   To test the BlueBoat example, use Camera B at 72°, rotation (−70°, 15°, 0°)
   with the X6 factory projection and IMU horizon leveling enabled.
3. Scrub and watch the coverage label. **Fit pitch** finds the nearest whole
   pitch that fits while keeping FOV, yaw and roll. **Fit FOV** sets the widest
   horizontal angle that fits the displayed frame. **Fit range** checks every
   frame from In to Out and sets one fixed FOV for the current view. In Both
   mode, the fit must work for both lenses. Recheck after changing aspect,
   rotation, calibration, stabilization or trim.
4. Coverage measures the 180° hemisphere. Lens guards, occlusion and an
   inaccurate sensor calibration can still affect visible pixels. Stripes in
   preview mark unavailable rays, which export as black. No seam, optical flow
   or pixels from the other lens are used. Color tuning applies to each view.
5. **Both** appends `_A` and `_B` to MP4 and EXR filenames. The files are
   exported in order. A completed first file stays available if the second is
   cancelled. In reconstruction datasets a paired view expands into two views
   per timestamp, A then B, with separate intrinsics records and orientations
   at the same GPS camera position. No per-lens translation is estimated.
   Save separate A and B views under **Reconstruction views** and export
   **All saved views** to use different angles or FOVs for each camera.

The Lens A/B entries on the 360° calibration toolbar are ungraded diagnostic
previews. Use **Lens processing** for lens-relative framing and export.

**Two-track INSV:** matching square lens tracks are staged
into two temporary MP4 views. C# copies the container and changes the other video
track's index box to a same-size `free` box; compressed samples and chunk offsets
are retained. Unity decodes both streams, verifies equal timestamps, and copies
their GPU images side by side for the existing dual-fisheye mapping. No external
demuxer, transcoding or native plugin is used by the tool. Staging needs roughly
twice the source file size in temporary disk space. Copies are removed on unload,
cancellation or window teardown. Single-track INSV uses one temporary MP4 copy.
Other multi-track layouts are rejected rather than silently dropping a lens.
Variable frame timing can be previewed using the CPU decoder, with lens timestamps
checked during decoding. Video export accepts constant timing and a single matching
one-frame interior gap; it repeats the preceding frame in that gap and records the
adjustment in the export report. Other variable timing remains unsupported.
Source properties list each audio track and its channel count. **Export audio
channels as WAV** saves the full source as separate 16-bit mono WAV files for
each track and channel, without changing the source. These files do not follow
the video In/Out range; the regular MP4 export preserves only the first audio track.
Channel numbers describe the container order, not identified microphones.

To include a separate camera backup WAV, use **Import companion WAV** under
Audio mix. Its waveform appears in a second synchronized timeline lane; dragging
either lane scrubs the shared playhead. Adjust **WAV start offset** to align it
(positive starts the WAV later), and set independent linear video and companion
gains (1 is unchanged). Export mixes both feeds into one audio track and clamps
peaks to ±1. The WAV must be mono/stereo 16-, 24-, or 32-bit PCM or 32-bit float,
at the same sample rate as the video's mono/stereo audio. Samples outside the WAV
are silent. Audio preview is currently muted, so audition the mix in the exported
file; an external WAV is read into memory and is not imported into Unity assets.
If the embedded audio ends up to 50 ms before the selected video's end, export
pads that embedded feed with silence and still mixes any companion WAV samples.
The JSON report records the padded sample-frame count. Earlier audio loss and
invalid decoder blocks remain export errors.

Verified sample `VID_20261022_155336_00_001.insv` has two 3840×3840 HEVC lens
tracks at 50 fps, giving a combined **7680×3840** input, 4,997 frames / 99.94 s,
and stereo 48-kHz AAC. The input is 10-bit BT.709; current decoder textures and
H.264 export are **8-bit SDR**. Stitching/grading now retain FP16 linear working
values on supported devices before the final SDR resolve. Generic/manual lens
mapping remains the default; supported X6 v6 factory projection is opt-in (below).
Gyro calibration, FlowState and camera-specific Log/HDR transforms are not applied. A high-resolution
source costs more decode time and memory; it is not a guarantee of 50-fps Editor
playback. Output resolution remains the explicit user setting. The current
Windows H.264 path was verified up to 4096×2048 at 50 fps; 7680×3840 was rejected
by encoder initialization. Larger projection sizes can instead be used for EXR
frame output, subject to GPU memory and the 8192-pixel dimension limit.

Validation in Unity 6000.6.7f1 / DX12 on RTX 5090 Laptop GPU: **48/48 video
EditMode tests passed**, including paired-lens staging/cleanup, distinct-lens GPU
composition, synchronized seeks, color bypass/neutral behavior and diagnostic
isolation, CPU/GPU whole-frame preview scaling, paired GPU seeks, curve ramps,
shadow/highlight behavior and muted-color vibrance. A native 0.00–0.40-s export from the supplied INSV completed at
2048×1024 with 20 H.264 frames, 19,200 audio sample frames, SHA-256 and color
settings in its report. This validates the short path, not full-clip 8K export,
factory-quality stitching or other codec/platform combinations. Offline ffprobe
was used to inspect stream metadata and the encoded sample, not by the product.

Choose the source layout explicitly: **Dual Fisheye** for two side-by-side lens
circles, or **Equirectangular** for already stitched media. Output choices include

- **Equirectangular:** full 360 × 180 degrees, requiring a 2:1 output size for
  the existing sphere playback workflow.
- **Cylindrical:** full horizontal panorama with adjustable vertical FOV.
- **Perspective:** flat camera view with horizontal FOV and aspect-correct
  vertical coverage.
- **Equirectangular crop** with linear longitude and latitude around the
  selected view. Vertical span equals the horizontal FOV divided by aspect.

Use view rotation for framing; expand **Lens calibration** for normalized lens
centers/radii, per-lens Euler rotations, full lens FOV and angular seam blending.
Defaults describe a generic equidistant dual-fisheye layout, not a calibrated
Insta360 model. Experimental GPU seam correspondence is available after geometric
alignment. Supported X6 factory projection and experimental gyro stabilization
are opt-in below. Spherical MP4 metadata injection is not implemented.

#### BlueBoat GPS and reconstruction images

The **BlueBoat GPS** foldout below **IMU stabilization** is off by default.
It uses just the loaded recording and the selected ArduPilot DataFlash BIN.
The reader, coordinate conversions and metadata writers live in the Utility
Editor assembly. No external decoder, GIS package or runtime script is required.

1. Load a clocked INSV. For X6 use the embedded factory calibration with reversed
   tracks. Stabilization remains optional. Both IMUs can be matched even with
   stabilization disabled.
2. Enable **Use BlueBoat BIN**, browse for a BIN, and choose **Analyze BIN &
   generate GPS frames**. A new `<video>_FP` directory beside the video is the
   default. The tool checks GPS coverage over the entire recording before using
   it. The timeline shows corrected UTC, camera coordinates, elevation and fix
   quality at the playhead. A positive manual adjustment samples later boat data.
3. Set **Water elevation** in your declared vertical reference, **Lens above
   water** at rest and **GPS to lens** in boat axes (right, up, forward), all in
   metres. Zero values are usable placeholders. Height is the level lens height,
   so the offset Y component contributes only the change under tilt. Disable
   **Apply tilt to height** to keep elevation constant. The original altitude
   stays in `Frames.csv`. There is no wave heave or geoid model. Only use the
   exported height as an absolute altitude when the reference is known.
4. Select **Regenerate from cache & save project** after changing GPS options
   or to save views, trim, stabilization, calibration, and export choices.
   **Open recording project** restores `Project.json`. Keep the original files
   at their recorded paths. File lengths and modification times are checked,
   along with a SHA-256 hash of `Telemetry.bin`. The cache stores the relevant
   fixes and boat attitudes. Loading reconstructs the scrubber table from it.
   `Alignment.json` and `Frames.csv` are inspection copies. Reanalyze after
   replacing a source, choosing a fresh project directory if required.
5. In **Scene visualization**, create the proxy, then scrub or play in Edit Mode.
   The scene keeps an EditorOnly transform hierarchy. Parent a model under
   `FP_BlueBoat_Recording/BlueBoat/Model`. The boat, antenna, physical camera
   and virtual camera have distinct transforms. Cyan and amber show elapsed
   and remaining track, yellow shows lens forward and white shows the selected
   view. Scene drawing and optional follow are active while the tool is open.
   The first aligned fix is the local origin. Unity X/Y/Z are east/up/north,
   in metres. Save the scene to persist the hierarchy. Use **Use selected
   recording root** to reconnect a selected proxy after closing the window.
6. Choose **Perspective** for rectilinear reconstruction images. Set rotation,
   resolution and horizontal FOV. In **Reconstruction views**, enable **Aim on
   panorama**, click to centre the projected outline, then disable it to check
   the actual export. **Aim along bow at playhead** sets a framing angle at
   one instant. It does not override stabilization on subsequent frames.
   Save named views to export several directions in one decode pass. For a full
   panorama the Scene view shows a sphere instead of a pinhole frustum.
7. Set In and exclusive Out. In **Reconstruction export** choose the current
   camera or **All saved views**, a target and a new directory. **Skip after In**
   is an initial source-frame offset. **Every N frames** is the stride. At
   50 fps, 10 gives five images per second per view. The raw RGB estimate is
   uncompressed. JPEG quality, EXIF geotags, camera files, pose columns, CSV
   and JSON are selectable. PNG uses sidecars. A metadata-only export retains
   the same image names. Completed datasets are never overwritten.

**Clock and pose conventions.** The reader follows the BIN's FMT definitions
for GPS, GPA, ATT and IMU instance zero, using GPS week/time-of-week with leap
seconds and the onboard measurement clock where available. It rejects invalid
fixes, gaps over 0.5 s in GPS or 0.25 s in attitude, and uncovered endpoints.
The X6 millisecond timestamp takes precedence over the coarser MP4 movie
creation time. Verify this fallback because some cameras write a different clock.
Nearest sampling breaks ties toward the earlier fix. Interpolation uses the
short longitude arc and retains quality fields from the nearer observation.

The IMU modes compare smoothed angular speeds over a ±10 s search, reject
ambiguous peaks and fit the camera-to-boat rotation from the full gyro vectors.
Drift correction requires at least four accepted windows, a significant slope
under 1,000 ppm and over 10 ms accumulated drift. Weak matches fall back to
clock time or manual orientation. Check the bow and horizon. The mount trim
is relative to the estimate when enabled, otherwise it is the entire mount
rotation. The camera heading uses boat ATT yaw. A match score measures shared
motion, not absolute heading accuracy. Clock correction, signal delays and
mount errors remain possible. The GPS control is separate from the renderer’s
camera IMU timing control.

**Exchange files.** `V00_F00000010.jpg` means view zero and source frame ten.
JPEG GPS IFDs include WGS84 position, UTC, elevation and estimated image
direction. `Images.csv` and `Images.json` carry per-image geography and optional
camera-to-world XYZW quaternions in Unity coordinates. `Recording.json` records
the origin, alignment, settings and view order. For perspective views
`Camera_NN.json` uses pixel focal length and a centred principal point. Other
projections have zero pinhole focal length and explicit angular extents.

| Target | Additional output and use |
|---|---|
| Generic | Common image and metadata files |
| Meshroom | `CameraInit.csv` lists per-image parameters. All-perspective sets also provide `CameraInit.sfm` with AliceVision 1.2.1 views, absolute image paths and pixel intrinsics. |
| RealityCapture / RealityScan | `FlightLog.csv` with filename, longitude, latitude, height. Choose the matching geographic order on import. |
| iTwin Capture | `PhotoPositions.txt` with tab-separated filename, longitude, latitude, height for photo-position import |
| ArcGIS Drone2Map | `GPS.csv` with headers and latitude before longitude |
| Cesium | `Cameras.geojson` point features for the camera locations |
| Gaussian splatting | `transforms.json` with perspective intrinsics and camera-to-world matrices in local ENU, OpenGL camera right/up/back |

These files provide starting estimates for reconstruction. Inspect overlap,
moving water, stitching artifacts, vertical reference, image direction and
coordinate mappings before treating positions as constraints. Reconstruction
software versions differ in import options. Profile generation alone does not
establish end-to-end compatibility with a specific installation.

**Timed MP4.** With **Embed GPS in MP4** enabled, use the ordinary MP4 export
buttons. The encoder's temporary movie receives a `meta` track with `mett`
entries of type `application/json`, one sample per output frame. Each contains
the original frame number, corrected UTC, position, accuracy, effective
rotation and projection. This is distinct from a global location or spherical
playback tag. Readers must support timed metadata and this JSON schema.
The video report hash includes the track. Disable GPS to keep the original
video-only workflow. Treat geotagged media, projects and paths as sensitive
when sharing.

#### Processing precision and EXR frames

The status panel separates **native decode**, **processing** and **output**
precision. Supported devices use an FP16 linear RGB working texture, then resolve
to the existing 8-bit preview/MP4 format. An unsupported device retains the 8-bit
path. No GPU readback is added to preview playback. The working texture adds
64 MiB at 4096x2048, plus the existing SDR output texture.

**Export current frame (16-bit EXR)** re-decodes the displayed timestamp at full
source resolution and renders the current projection/color settings into FP16.
It excludes preview grids and diagnostic modes. Enter a full **Output EXR** path,
or leave it empty to derive a frame filename from **Output MP4**. If neither is
provided, the Save dialog is used; automated sessions can use the direct path.
Existing image/report files are protected from overwrite. The ZIP-compressed
half-float linear EXR has a JSON sidecar recording timestamp, settings, source
decode precision and processing/output interpretation. This is single-frame
export; an image-sequence transport has not been added.

**This does not deliver end-to-end 10-bit camera precision.** A controlled
lossless HEVC Main10 ramp with 877 distinct luma levels produced only about 220
levels through both the Editor decoder and public GPU VideoPlayer paths on the
tested Windows/Unity backend, including FP16/FP32 targets. Floating-point storage
does not recover those discarded distinctions. Current creative curves also
remain SDR and can clip; EXR does not turn this into camera RAW or HDR.

The [precision qualification and implementation plan](Editor/Video/FPVideoPrecisionPlan.md)
records evidence, acceptance gates and remaining work: native high-bit-depth
ingest/output, broader camera qualification, scopes, advanced grading/LUTs and
rolling-shutter correction. Factory projection and experimental X6 motion are delivered.

#### X6 factory lens projection (experimental)

For supported two-track X6 recordings, expand **Lens calibration** and choose
**Load embedded factory calibration**. The tool reads the bounded v3 trailer and
its `offset_v6` protobuf field in managed C#; it does not load a vendor SDK.
The supported model uses each lens's measured unified-sphere parameter, focal
lengths, principal point, three-axis rotation and 13 radial/tangential/thin-prism
coefficients. Calibration coordinates are scaled from the recorded calibration
frame to the decoded image; they are not assumed to be coded-video pixels.

Turn **Factory projection** off to compare with the unchanged manual calibration.
Manual centers/radii/rotations are disabled while factory mapping is active.
**Coverage full FOV** controls the coverage cutoff, not radial scale. Seam placement,
blend width, grading and optional seam flow still apply. Diagnostics, preview,
EXR and MP4 all use the same projection. **Reverse lens/track order** defaults to
the file's declared layout and remains an explicit override for scene review.
The first decoded track anchors the forward/upright view.

**Analyze recording overlap** samples three source times (15%, 50%, 85%) with an
independent CPU decoder at 512 pixels per lens. It combines their brightness,
fits a circular boundary to visible non-black edges, subtracts the adjustable
boundary safety margin (default 1% of lens-image width), and projects the fitted
boundaries through the recording's factory model. It reports paired angular FOV
ranges, one-degree equatorial overlap bands, and estimated fractions of the sphere
covered by both lenses or neither. The separate one-degree map uses cyan for lens 1,
magenta for lens 2, white for both, and black for neither. The estimate ignores
the current FOV cutoff, and changing the margin, recording, or lens order makes it
stale. It never changes export or FOV settings. Dark content, exposure, lens guards,
obstructions, codec edges, circular extrapolation beyond clipped image edges and
the three-frame sample can bias the result. The fit rejects insufficient evidence,
but cannot guarantee edge pixels are useful for matching. It does not read vendor
masks or assess feature correspondence, near-field parallax or stitching quality;
this is an exploratory image-boundary estimate, not a verified physical lens FOV.

This version evaluates geometry at infinity. Recorded lens translations are
retained for provenance but are not applied; nearby subjects can retain parallax.
Rolling-shutter correction and per-body vendor mask polygons are not applied.
IMU presence alone does not enable stabilization. Unsupported or damaged metadata leaves manual playback
available. A different file's factory fingerprint disables an active factory mode
until its calibration is explicitly loaded.

Calibration-only JSON **v4** stores factory geometry, track binding and mode beside
the preserved manual fields. Versions 1–3 remain readable and select manual
projection. Output framing, trim and grade are preserved when applying a profile.
Export settings record the exact model parameters and fingerprint.

Bench validation compares C# mapping to independent double-precision reference
vectors within 0.02 source pixels and GPU mapping to CPU within 0.25 pixels at
7680x3840, including overlap directions. This validates the numerical mapping,
not equivalence to Insta360 Studio or factory-quality near-field stitching.
See the [qualification plan](Editor/Video/FPVideoPrecisionPlan.md) for conventions
and primary algorithm references.

#### X6 IMU stabilization (experimental)

With the recording's factory projection enabled and its declared reversed track
order selected, expand **IMU stabilization** and choose **Load IMU motion**.
After the bounded background read and Burst fusion complete, enable **Stabilize
motion**. **Level horizon** removes tilt; **Smoothing (s)** controls a source-time
forward/back quaternion filter. Higher values steady more motion and can anticipate
movement. **Relative direction lock** anchors yaw to **Heading reference (s)**;
use **Reference at playhead** to set it. Existing view rotation still provides framing.

**Timing offset (ms)** adds a manual adjustment after the camera's recorded offset;
positive values use later sensor poses. Start at zero. Preview, MP4 and EXR use the
same full-recording clock, including late trims and backward scrubbing. Reports
record the method, timing and settings. Applying a lens profile disables motion
until it is explicitly re-enabled.

The current sensor map is qualified against image motion on the supplied X6
stream-type-4 recording. Gyro fusion uses gravity-gated tilt correction; sustained
acceleration can still bias the horizon and relative heading can drift. This does
not reconstruct proprietary FlowState, absolute compass heading, rolling-shutter
correction or near-field parallax correction. Other camera layouts remain unsupported.

#### Color tuning

Expand **Color tuning**, then enable **Apply color tuning** for the Composite
preview and normal exports. It works on decoded media in either source layout,
including the current LRV and supported paired-track INSV workflows. INSV layouts
and platform codec support still vary.

- **Exposure:** −4 to +4 stops.
- **Contrast:** 0–2, with a linear-light 0.18 pivot; neutral is 1.
- **Saturation:** 0–2; 0 is grayscale and 1 is neutral.
- **Temperature / Tint:** −1 to +1 relative cool/warm and green/magenta RGB balance.
  These are artistic controls, not measured Kelvin or camera-profile corrections.
- **Tone curve:** Neutral, Soft film, Flat Log113 (creative), Custom gamma,
  Vivid, Shadow detail, or Vivid + shadow detail.
- **Curve strength:** 0–1, mixed with the normally graded image. Custom gamma
  exposes **Midtone gamma** (0.5–2.5): 1 is neutral, above 1 lifts midtones.

Curves run after exposure/balance/contrast/saturation. Soft film uses the original
creative display-code curve `0.5*x + 0.5*x*x*(3-2*x)`. Custom gamma uses
`pow(x,1/gamma)` on display code. Flat Log113 uses
`log(1+112*linear)/log(113)` as its target display code, based on the equation in
[GoPro Labs' LOGB documentation](https://gopro.github.io/labs/control/tech/).
Strength blends display-code values, with piecewise sRGB conversion to/from
Unity's linear working values. Neutral, strength zero, and gamma one bypass the
curve exactly. Defaults remain Neutral. The Flat Log113 look **does not decode
Protune/CineStyle footage**, reproduce a complete manufacturer profile, perform
a gamut transform, or recover captured dynamic range. It is a creative option
for the currently decoded SDR image. No third-party LUT or source code is bundled.

**Vivid** adds a gentle luminance S-curve and boosts muted colors more than highly
saturated ones. **Shadow detail** lifts linear luminance with
`target = Y + 2*Y*(1-Y)^6`: darkest nonzero values rise most, while highlights
largely retain their original brightness and true black remains black.
**Vivid + shadow detail** combines the lift with the vivid look. All three use
uniform chroma scaling toward the target luminance to fit the SDR gamut rather
than clipping channels independently. Strength controls the final mix; start
around 0.5. These are original creative looks, not manufacturer LUTs. Shadow lift
can reveal noise and cannot recover clipped data or create spatial detail.

Curve validation in the active Linear-color-space Editor uses a 256-step grayscale
ramp, checked against independent double-precision formulas within 0.009 encoded
RGB units (including 8-bit quantization). All curves must remain finite, bounded,
monotonic and preserve black/white endpoints. Zero strength, bypass and gamma one
must retain the baseline pixels exactly. A five-frame, full-source INSV export
with Flat Log113 at 0.5 strength also completed with audio, hash and curve settings
in the JSON report. Gamma-project rendering and other graphics backends remain
unqualified; these are creative SDR curves, not manufacturer color equivalence.

Grading runs in the existing projection shader after stitching, with no additional
readback or native dependency. Toggle **Apply color tuning** to compare with the
ungraded image; **Reset color tuning** restores neutral values. Changes support
Undo and survive Editor reloads. Settings are copied into export snapshots and
recorded in the existing JSON report. Calibration-only JSON files preserve the
current output grade rather than storing or overwriting it.

The Source preview, lens/overlap/difference/flow diagnostics and correspondence
inputs remain ungraded. Output tuning cannot fix an exposure mismatch between
the two lenses. This is the current SDR pipeline, with clipping at the output;
automatic Log/HDR transfer, camera gamut transforms, LUTs and HDR export are not
implemented. Higher-resolution media does not by itself establish its color space.

#### Lens calibration workspace

Pause on a useful frame, open **Calibration**, and select a diagnostic view from
the toolbar above the preview:

- **Lens A / Lens B:** each reprojected hemisphere on its own; uncovered areas are
  black. These are mappings into the selected output view, not the raw circles.
- **Overlap Overlay:** superimpose both lenses where they overlap. **A mix** moves
  from lens B at 0 to lens A at 1; non-overlap areas are dimmed for context.
- **Difference:** absolute RGB difference in the overlap, with adjustable gain.
  Identical samples are black. Bright edges expose mismatch; exposure differences
  and parallax can also produce a nonzero difference after geometric alignment.
- **Coverage:** cyan for A, magenta for B, white for both and black for neither.
- **Composite:** the final blend. Diagnostics and the grid are preview-only;
  normal exports always render Composite.

Use the wheel over the output image to zoom around the pointer (1–8×), middle-drag
to pan, **Grid** for alignment guides, and **Reset zoom** to reframe. Zoom is only
an inspection crop and never changes export framing. Preview render resolution
increases with zoom up to the output width / 4096-pixel preview cap. Hide **Source**
to give the calibration image the full viewer width.

Use A as a reference and adjust B's rotation to align stationary distant features.
Refine centers, radii and FOV while checking more than one part of the seam.
**Independent lens B** enables a separate B FOV/radius instead of the shared
default values. No factory-calibrated X6 preset is supplied: the generic starting
values still need calibration against the recording.

**Directional seam** is opt-in. Its yaw rotates the split plane in source
spherical coordinates, and **Blend width** controls the angular transition
(0 degrees is a hard cut). Place the transition inside valid lens overlap; when
only one lens covers a direction, that lens is used. The disabled/default mode
retains the original edge-feather blend. Narrowing or moving a seam can avoid a
difficult subject, but does not correct geometric misalignment or depth-dependent
parallax. Global **View rotation** changes framing rather than relative alignment.

**Save calibration** / **Load calibration** explicitly write/read a versioned
calibration-only JSON file. They preserve output dimensions, bitrate, projection,
view rotation and timeline settings. Loading is validated before applying and
supports Undo. Calibration name and mapping/seam settings are also recorded in
export reports. No calibration files are created automatically in the media folder.

#### Native GPU seam flow (experimental)

Under **Lens calibration → GPU seam flow**, enable **Farnebäck correction**.
This enables the directional seam and estimates correspondence between the two
lenses at the same timestamp. Lens A remains fixed; accepted matches warp lens B
before blending. C# and a Unity compute shader implement polynomial expansion,
an image pyramid and bidirectional consistency checks. No OpenCV, native plugin,
Python, model weights or inference package is used by the tool. Compute shaders
and float32 random-write render textures are required.

Keep geometric alignment first: 196.4° was the user's best shared-FOV setting on
the supplied X6 recording, not a factory calibration. Start with flow resolution
512, five iterations, maximum warp 2°, strength 1 and minimum confidence 0.5.
The maximum-warp control supports 0.1–10°.
Resolution is the seam chart height, independent of export dimensions. Lowering
it reduces cost; raising it increases cost and memory. The default pair of charts
is 208×512 in total and owns about 31 MiB of reusable float32 textures.

- **Flow Vectors:** direction as hue, angular magnitude/confidence as brightness.
- **Flow Confidence:** white indicates stronger correspondence; black is rejected
  or outside the seam charts.
- **Warped Difference:** corrected RGB residual; magenta marks rejected overlap.
  Compare with the ordinary **Difference** view on a frozen frame.

Uncertain overlap retains the ordinary uncorrected seam blend and its feather width. The two seam charts are
independent, limited to ±80° elevation; poles retain ordinary stitching. Matching
is bounded. Strength zero matches ordinary stitching. Optional **Temporal smoothing**
filters reliable displacement vectors across consecutive source frames; it does not
average video pixels. Start with **Response time** 0.08 s and **Motion reset** 1°.
Higher response times reduce jitter but add lag; lower motion-reset angles reject
history sooner when displacement changes. Low-confidence matches, local appearance
changes and poor warped photometric matches discard history at that pixel.

Seeks, reverse steps, skipped frames, calibration/flow-setting changes and raw
diagnostic views reset history. Repainting a paused frame never integrates it
again. Preview and export share the filter, independent of preview resolution;
they agree when started at the same frame with the same consecutive sequence.
Each export starts fresh at **In**, without hidden preroll, so its first frames
can differ from a preview that has already warmed up. Smoothing owns another
4.9 MiB at default resolution and remains off by default. Water, reflections,
occlusion, nearby subjects and thin objects can still produce seams or flicker;
this is not motion-compensated temporal tracking or camera stabilization.
Inspect a short moving export before a full clip. Diagnostics remain preview-only;
enabled correction applies to normal Composite exports. Flow is off by default.

Calibration JSON version 3 stores flow and temporal settings; version 2 loads with
temporal smoothing disabled, and version 1 loads with flow disabled. Export reports
include settings and both method descriptions. See [validation evidence](Editor/Video/FPVideoFlowValidation.md)
for the measured scope and limitations; OpenCV equivalence is not claimed.

Drag the ruler/lane to scrub, drag the blue/orange bookends to trim, use the wheel
to zoom around the pointer, middle-drag to pan, and **Fit** to see the full source.
Space toggles playback, Left/Right steps by one source frame (Shift: ten), and I/O
sets the export bookends. Requested and displayed timestamps remain separate;
scrub requests are coalesced and a bounded cache at the selected preview resolution is used.
**Preview detail** selects 1024 (fastest), 2048 (balanced/default), 4096 (detailed),
or Full source. In CPU preview, Unity decodes to a full-size CPU frame; a parallel Burst job
bilinearly resizes CPU pixels before uploading only the smaller preview. This is
not a proxy transcode or GPU-resident codec path. Normalized lens
mapping remains the same. The status line shows actual decoded preview dimensions.
Changing preview detail resets playback, cache and flow history, without changing
export dimensions or the full-resolution export decoder. The existing installed
Unity Burst package is reused by the Editor assembly; no package is installed.
Use Full source when
inspecting fine detail; zooming a smaller preview cannot restore native pixels.
Preview resizing can change estimated flow relative to full-resolution inputs;
use Full source when validating the export seam on a frozen frame.

On the supplied paired 3840×3840/50-fps INSV, a warmed eight-frame main-thread
decode/upload-submission probe on RTX 5090 Laptop / Unity 6000.6.7f1 / DX12 measured
median **119.48 ms** at 7680×3840 and **53.51 ms** at 2048×1024 (max 128.83/54.95 ms)
in the same corrected-scaling run. An earlier 21-ms probe used a cropped
destination and was rejected by visual/spatial validation; it is not a valid
scaled-preview result.
These are Editor decode-path timings, not GPU timestamps or guaranteed playback
rates. The 50-fps budget is 20 ms before other work; reduced previews can still
drop frames. Stitching, flow and grading already run on the GPU. CPU preview
still uploads CPU pixels. CPU Play uses sequential native decoding at the source frame rate, independently of
the 80 ms drag-scrub throttle. A wall-clock playhead permits bounded forward
catch-up after missed Editor updates; distant jumps resume via a seek. The status
line distinguishes sequential playback from scrub preview and shows decode time.
The source/output preview split is resizable. Preview playback is muted; export
can preserve the first source audio track.

#### GPU texture preview (experimental)

Enable **GPU texture preview** near Preview detail to use public Unity
`VideoPlayer` components exposing GPU textures. Each ready lens frame is copied
into its own preview texture before matching frame indices are copied into the
source atlas on the GPU; no application-side
CPU image upload, resize or readback occurs during playback. A normal
`EditorApplication.QueuePlayerLoopUpdate` pump lets preparation and playback
advance in Edit Mode. No Play Mode transition, new plugin or external decoder is
required. The earlier undocumented VideoPlayback/GetTexture probe that crashed
the Editor is **not** used by this backend.

This mode is opt-in and accepts constant-frame-rate sources or a single matching
one-frame timing gap in the lens tracks. The gap holds the preceding image and
the later frames map back to their source timeline. Other variable timing is not
supported by this GPU preview. Preparation
and seeks are asynchronous; serial seeks coalesce drag requests and only matching
actual frame indices are published. Paused repaints do not republish a frame.
Continuous playback allows Unity to drop late frames when supported, keeping
preview near real time under Editor load. Each scrub seek disables dropping again
so the requested frame is delivered exactly; export remains frame-accurate.
The transport follows presented GPU frame times during playback. Preview is muted,
keeps one GPU atlas rather than a CPU frame cache, and disposes players/textures
when switching backend, changing detail or closing/unloading. Native decoder
errors/timeouts appear in-window; turn this option off to return to CPU preview.
Native codec/hardware-decoder selection remains Unity/OS/driver-dependent: direct
GPU textures do not establish driver-level zero-copy or guarantee hardware decode.
Export deliberately retains the full-resolution Editor MediaDecoder, audio timing
and MediaEncoder path; it still reads back the final output image for encoding.

Qualification used a separate temporary Unity 6000.6.7f1 project before active
Editor integration. Public VideoPlayer playback worked on D3D11/D3D12. The actual
backend then ran outside Play Mode in Linear color space on D3D12 / RTX 5090 Laptop
with two full 3840×3840 HEVC lenses and a 7680×3840 GPU atlas: **49.91 published fps**
over two three-second steady intervals, no errors, matching forward/reverse/rapid
seeks, stable pause and two complete create/dispose cycles. This is a short sample
result, not a full-clip/platform guarantee or an isolated GPU execution time.
At matched frame 100 (2.0 s), a 1024×512 comparison against the Editor decoder had
mean absolute encoded RGB difference **0.00351**, p95 **0.01569** (bounds 0.02/0.06).
The images are close, not bit-identical; codec conversion/resampling can vary.
Application-side hardware decode telemetry was not conclusively established.

A subsequent 35-second paired-lens stress test added 45 ms of main-thread work
per Editor update after ten seconds. Disabling frame drops accumulated **17.66 s**
of playback delay; allowing drops during playback ended at **0.026 s** delay with
no errors and matching lens indices at every sampled publication. The longest
publication gap was **0.176 s**. This measures latency under artificial Editor
load, not a guarantee of uninterrupted playback on every source/platform.

Playback validation on Windows, Unity 6000.6.7f1 / DX12, Intel Core Ultra 9 275HX,
using the 2048 × 1024 HEVC/25 fps LRV sample: 100 sequentially timed requests
previously presented 36 frames (median decode 6.59 ms, p95 1021.63 ms). With the
separate Play path, all 100 were presented (median 2.46 ms, p95 4.49 ms), below
the 40 ms source-frame budget. These are warm Editor preview/decode measurements,
not export, runtime Player, headset, or cross-platform performance guarantees.

Enter a full **Output MP4** path to export without a native file dialog (useful
when Unity runs with `-automated`). Leave it empty to choose a file through the
Save dialog. Existing files are protected from overwrite. A cancelled or unavailable
dialog now displays a status message with the direct-path alternative.

Run **Export 2-second test at playhead** before a full export. In/Out times are
quantized to source frames; Out is exclusive. Export retains the constant source
frame rate and validates decoded presentation timestamps. **Fast audio trim**
defaults on: for the qualified Windows Unity 6000.6 / 48 kHz native decoder, it
seeks on the integer PCM sample clock to five seconds before In, decodes that
bounded preroll, then writes the selected samples. This avoids decoding all
earlier video merely to advance the audio demuxer. The backend's measured
one-sample seek offset is compensated before preroll. Near-start trims, other
configurations, or disabling Fast audio trim retain the original sequential path.
Preparation shows percentage and source seconds remaining to decode; the JSON
report records the trim method, seek sample frame and preroll duration.

Validation compared sequential PCM against native near-seek PCM at three
nonzero trim points in an eight-second Unity-encoded stereo AAC fixture: maximum
error <1e-5, RMS <1e-6. Fast/sequential eight-frame exports retained 15,360 audio
sample frames and matched decoded output samples within 1e-5. Separately, a
1,024-frame stereo block captured from the running X6 export near source 794.41 s
matched the compensated five-second-preroll decode exactly (maximum/RMS error 0).
That isolated native decode took about 4.3 s versus scanning over thirteen
minutes of prior source time. These qualify this backend and sampled content;
they do not establish all-codec/platform equivalence. The sequential option
remains available for sources requiring separate qualification.

Variable-frame-rate export and fragmented MP4 sample tables are
unsupported. Even output dimensions from 16 to 8192 are accepted, subject to the
installed native encoder/GPU limits. Increasing dimensions adds no source detail.

**Export bitrate (Mbps)** defaults to 40, using H.264 High profile, a roughly
one-second GOP and no B-frames. Unity's implicit Baseline/default-rate encoder
produced progressive block/smear artifacts on moving-water footage, including
inside a two-second test; clip duration was not the cause. A 40 Mbps target kept
the end of that segment close to the uncompressed projected frame (35.7 dB PSNR,
versus 22.2 dB with the old settings). The target is not a guaranteed constant
bitrate; actual file size varies. A full 1799-second clip has a video budget of
about 9 GB at 40 Mbps, plus audio. The window displays an approximate size budget.

Export processes bounded batches (up to eight frames / about 12 ms of work per
Editor update, allowing a single slow native call to finish), refreshes progress
at 10 Hz and avoids uploading readback pixels to the GPU again before encoding.
Unity texture/decoder/encoder submissions stay on the main thread; arbitrary
worker-thread calls are not used. Hashing runs in the background. Progress shows
measured throughput and a remaining-time estimate. On the same Windows Editor
machine above, a 100-frame 2048 × 1024 source test improved from 44.6 fps with the
old defaults to 53.9 fps with the new high-quality settings and batched updates.
This short-run measurement includes UI scheduling and is not a long-run guarantee.

MP4 output uses Unity's native `MediaEncoder`; decoding uses a small,
version-checked reflection adapter for Unity's **internal** Editor `MediaDecoder`.
This is native but is not a supported public decoding API. It has been exercised
on Unity 6000.6.7f1; other Editor versions/platforms/codecs may reject the source
or lack that API. Failures appear in the window; no FFmpeg or new package is
installed automatically. Projection/rendering is shared by preview and export.

Export writes a temporary MP4, then calculates SHA-256 and publishes the MP4 plus
`<output>.mp4.json`. The report includes settings, source frame range, frame rate,
audio sample-frame count and a `video` manifest item using `FPVideoHashUtility`.
Fill in the download URL before adding that item to your hosted manifest. Both
output paths must be unused; existing files are never overwritten. Cancellation,
window closure and assembly reload dispose decoders/render resources and remove
partial files. An application crash may leave a temporary copy or partial export
for manual cleanup.

### FP Video Sphere Generator

FP Video Sphere Generator is an editor-only mesh authoring tool for creating video-ready playback surfaces. It can generate inside-out sphere meshes for 360 equirectangular video, ellipsoid meshes for stretched immersive volumes, and segmented quads for flat video surfaces, kiosks, billboards, or UI-style playback planes.

Open the tool from `FuzzPhyte/Utility/Video/FP Video Sphere Generator`.

The sphere path is backed by `FPVideoSphereBuilder`, which builds a UV sphere with equirectangular-friendly UVs, tangents, normals, and optional inside-out triangle winding. Inside-out output is the default because it is intended for placing the viewer or camera inside the mesh and projecting 360 video onto the interior surface.

#### FP Video Sphere Generator - How To Use It

1. Open the window from `FuzzPhyte/Utility/Video/FP Video Sphere Generator`.
2. Choose a `Shape`: `Sphere`, `Ellipsoid`, or `Quad`.
3. For `Sphere`, set `Mesh Name`, `Radius`, `Longitude Segments`, `Latitude Segments`, and whether the mesh should be `Inside Out`.
4. For `Ellipsoid`, set non-uniform `Radii` plus longitude/latitude segment counts.
5. For `Quad`, set `Width`, `Height`, segment counts, and whether the surface facing should be flipped.
6. Review the generated `Vertices` and `Triangles` counts before creating or saving the mesh.
7. Optionally assign a target parent, material, and `Add MeshCollider` setting under `Scene Output`.
8. Use `Create Scene Object` to create a live scene mesh, or `Save Mesh Asset` to save the generated mesh into the project.

#### FP Video Sphere Generator - Asset Workflow

* `Target Mesh` can reference an existing saved mesh asset when you want to rebuild a video surface in place.
* `Use Selected Mesh Asset` assigns the currently selected persistent `Mesh` asset as the overwrite target.
* `Overwrite Target Mesh` rebuilds the selected target asset while preserving references to that mesh asset.
* `Save Mesh Asset` saves a new mesh asset and updates any live scene object created by the tool to use the saved asset.
* Suggested file names include the shape settings, such as radius and segment counts, so generated assets remain easier to identify.

#### FP Video Sphere Builder Notes

* `FPVideoSphereBuilder.Build` sanitizes settings before mesh creation. Radius is clamped above zero, longitude segments are clamped from `3` to `512`, and latitude segments are clamped from `2` to `256`.
* Generated sphere vertices use `(longitudeSegments + 1) * (latitudeSegments + 1)` so the UV seam can close cleanly.
* UVs are written for equirectangular playback, with horizontal coordinates reversed as `1 - u`.
* When `GenerateInsideOut` is enabled, normals are flipped inward and triangle winding is reversed for interior viewing.
* Meshes with more than 65,535 vertices automatically use 32-bit indices.

### FP Video Cache Playback Wiring

FP Video uses a download-and-cache workflow rather than playing directly from
Azure. The manifest and video file can be hosted by Azure Blob Storage, but the
`VideoPlayer` receives a validated absolute path under
`Application.persistentDataPath`.

#### Cache Sync Flow

1. `FPVideoCacheBootstrap` creates `FPVideoCacheManager` from its assigned
   `FPVideoRuntimeConfig` and fetches the JSON at `Manifest Url`.
2. `RequestVideoAsync(videoId)` resolves the matching manifest entry. Each entry
   uses `id`, `version`, `fileName`, `downloadUrl`, `sha256`, and
   `contentLength`.
3. The manager checks
   `<persistentDataPath>/<Cache Root Folder Name>/<Videos Folder Name>` plus the
   per-ID JSON stored under `<Metadata Folder Name>`. A cache hit requires a
   matching version and any enabled size/hash checks. With hash validation
   enabled, `Strict` validation also hashes the cached video file.
4. A cache miss downloads to `<fileName>.downloading`, validates the completed
   size and SHA-256 when configured, moves it into the video cache, and writes
   the local metadata only after validation succeeds.
5. If the manifest or download is unavailable, an existing local copy can still
   be returned when its metadata and configured offline checks pass.
6. Every completed request flows from `FPVideoCacheBootstrap` through
   `FPVideoSimpleEventBridge`. `On Resolved Local Path` is the playback handoff.

Use `FuzzPhyte/Utility/Video/Hash Generator` to calculate the file hash and
length and to generate a manifest entry or wrapped `videos` collection. Changing
the manifest `version`, or changing the expected length or SHA-256 while its
validation option is enabled, makes the online cache check miss and triggers a
fresh download when a download URL is available.

#### Scene Wiring

1. Create a runtime config from
   `Create/FuzzPhyte/Utility/Video/Runtime Config`. Assign the Azure manifest
   URL, cache folder names, and desired validation settings.
2. Add `FPVideoCacheBootstrap`, assign the runtime config, and choose one owner
   for initialization. The normal runtime setup uses `Initialize On Awake`.
   Disable equivalent initialization on `FPVideoCacheTester` when both
   components are present.
3. Add `FPVideoSimpleEventBridge` and assign the bootstrap. Connect only
   `On Resolved Local Path` to
   `FPVideoPlayerPathReceiver.SetVideoPath(string)` for playback.
4. Add `FPVideoPlayerPathReceiver`, assign the target `VideoPlayer`, and use:
   `Prepare On Set = true`, `Play On Prepared = true`,
   `Stop Before Assigning = true`, and `Allow Frame Skipping = false`.
5. On the target `VideoPlayer`, use `Play On Awake = false`,
   `Skip On Drop = false`, and `Wait For First Frame = true`. Leave its clip and
   URL empty because the receiver switches it to URL mode and assigns the local
   path at runtime.
6. Configure the `VideoPlayer` render output separately. For Render Texture
   mode, assign a target texture and use that same texture on the material or UI
   that displays the video.
7. Request one video by its manifest ID, for example through
   `FPVideoCacheBootstrap.RequestVideoAsync` or the context actions on
   `FPVideoCacheTester`.

`On Request Success`, `On Source Was Cache`, and
`On Download Was Performed` are status outputs. Do not connect them to extra
`Prepare` or `Play` calls. `Preload All Videos On Initialize` also publishes a
completed request for every manifest entry; when a bridge feeds one
`VideoPlayer`, each resolved path will replace the previous one. Keep preload
disabled when one explicitly selected video should play.

#### Playback and Diagnostics

`FPVideoPlayerPathReceiver` stops the previous source, assigns the raw absolute
local path, prepares asynchronously, applies the frame-skipping policy, and
plays from `prepareCompleted`. `On Started Playing` is raised only from Unity's
actual `VideoPlayer.started` callback. Preparation and decoder errors are sent
to `On Path Assignment Failed`, and the receiver checks after
`Playback Progress Check Delay` that the frame number or presentation time has
advanced.

The receiver context menu provides `Prepare Current Video`,
`Play Current Video`, `Stop Current Video`, `Log Current Video State`, and
`Clear Assigned Path`. `Play Current Video` stops and prepares again when a
non-looping video is already at its end. If playback appears stalled, use
`Log Current Video State` and confirm that `prepared`, `playing`, frame/time,
`skipOnDrop`, render mode, and target texture match the intended setup.

`FPVideoPlayerPathReceiverTests` provides asset-independent Play Mode coverage
for path assignment, empty-path failure reporting, start-event timing, and
completed-video detection. It intentionally does not search for or decode an
arbitrary video file; real codec and render-output verification remains a scene
test with known media.

### Segment and Combine from the connected Editor

With the project open in Edit Mode, run these commands from the package root using PowerShell and Unity CLI. Use an existing, readable **Decompress On Load** audio asset. The commands leave its importer and the two Editor windows alone.

```powershell
$project = 'C:\Projects\MyUnityProject'
& './Tools~/audio-edit.ps1' preview -ProjectPath $project -InputPath ./edit.json
& './Tools~/audio-edit.ps1' export -ProjectPath $project -InputPath ./edit.json
```

Preview renders in memory and reports frames, channels, frequency, seconds and peak without playing or writing audio. Export uses the same settings and creates a **new** 16-bit PCM WAV under an existing Assets folder. It refuses existing files and imports the result. Each request has one output. Keep source recordings separate and check timing again after cuts.

For Segment, use one track. Times in seconds refer to the original clip. An omitted or zero `outTime` uses the end of the clip. Mutes keep duration. Cuts remove time and an optional seam crossfade shortens each join by its overlap. Use zero or omit `fadeMs` for exact cuts.

```json
{
  "operation": "segment",
  "tracks": [{"assetPath": "Assets/Line.wav", "inTime": 0.1, "outTime": 2.8}],
  "regions": [
    {"action": "mute", "start": 0.2, "end": 0.3},
    {"action": "cut", "start": 1.2, "end": 1.4}
  ],
  "fadeMs": 5,
  "outputAssetPath": "Assets/LineEdited.wav"
}
```

For Combine, `start` places the selected audio's first frame on the output timeline. Each track accepts source `inTime` and `outTime`, gain in dB, and linear fade durations in seconds. Gaps produce silence. Overlaps mix. The first clip supplies the default rate and channel count. Choose mono or stereo at 8000–192000 Hz. An over-range mix is scaled to fit by default. Set `hardClip` to true to clamp instead.

```json
{
  "operation": "combine",
  "tracks": [
    {"assetPath": "Assets/LineEdited.wav", "start": 0, "gainDb": -3, "fadeOut": 0.05},
    {"assetPath": "Assets/Reply.wav", "start": 3.0, "fadeIn": 0.02}
  ],
  "frequency": 48000,
  "channels": 1,
  "outputAssetPath": "Assets/Dialogue.wav"
}
```

The Editor entry points are `FuzzPhyte.Utility.Editor.FPAudioEditCli.Preview(json)` and `Export(json)`. For C# callers, `Render(Request)` returns a temporary AudioClip. Destroy it when finished. Use short clips since the tools hold samples in memory. No service key or network request is needed for local audio editing.

### FP Audio Segment Tool

FP Audio Segment Tool is an editor-only AudioClip trimming and cleanup helper. It lets you preview a source clip waveform, choose an in/out segment, add independent mute or cut regions, and export the processed result as a WAV asset.

Open the tool from `FuzzPhyte/Utility/Audio/Segment Tool`.

#### FP Audio Segment Tool - How To Use It

1. Select an AudioClip in the Project window or assign one in the `Source Clip` field.
2. Use `Segment (In/Out)` to choose the main segment window.
3. Move the `Playhead` with the slider or by clicking in the waveform.
4. Use `Set In = Playhead`, `Set Out = Playhead`, `Jump Playhead to In`, and `Jump Playhead to Out` to refine the segment.
5. Use the region picker to add `Mute` or `Cut` regions independent of the main in/out segment.
6. Use `Play Segment (in/out)` for the raw segment preview, or `Play Segment + Regions` to preview the segment after mute/cut regions are applied.
7. Use `Create In-Memory Segment` or `Save Segment as .wav in Assets` to create the output clip.

#### FP Audio Segment Tool - Region Notes

* `Mute` regions preserve timeline length and silence the selected span with edge fades.
* `Cut` regions remove the selected span and compress time, with small crossfades at joins.
* Region overlays are drawn on the waveform so the selected cleanup regions stay visible while adjusting the playhead.
* The processed export path applies the main in/out segment first, then applies region edits within that segment.
* `Waveform Thickness` controls preview amplitude display only; it does not change the exported audio.

### FP Audio Combine Tool

FP Audio Combine Tool is an editor-only multi-clip audio assembly window. It is intended for building a combined WAV from several AudioClips while preserving per-clip trimming, spacing, ordering, gain, and inclusion settings.

Open the tool from `FuzzPhyte/Utility/Audio/Combine Tool`.

#### FP Audio Combine Tool - How To Use It

1. Open the tool and either assign an existing `FPAudioCombineData` asset in `Mix Data`, or enter a `Name` and `Folder` so `Save` can create one for the current stack.
2. Drag AudioClip assets onto `Drop AudioClip(s) Here`, or use `+ Add` in the `Stack` panel to create an empty clip row.
3. Use the left parameter stack to adjust each clip. The matching right-side timeline row updates in the viewer.
4. For each clip, use `Segment` or the `In` and `Out` fields to trim the source audio. Trimming the left edge holds the clip's timeline position and removes audio from the front instead of sliding the clip earlier.
5. Place clips with the `Start` field, the `Move` slider, `Start = Playhead`, `After Prev`, or by dragging the clip block directly in the right-side viewer.
6. Use `+ Fade In` and `+ Fade Out` to add per-clip fades. Drag the fade edge handle to change fade length, or drag the small curve handle on the fade curve to adjust `In C` or `Out C`.
7. Move the `Playhead` with the slider, by clicking the overview, or by grabbing the playhead handle in the top timeline viewer. Use `Play From Playhead`, `Play From Beginning`, and `Stop` to preview the current mix.
8. Use `Set Export Start {` and `Set Export End }` to drop export bookends from the playhead. Export start and end are validated so the start cannot sit after the end.
9. Use `Create In-Memory Combined Clip` or `Save Combined as .wav in Assets` to generate the combined output.
10. Use `Save` to write the current clip stack, mix settings, bookends, colors, gain, fades, lock states, and mute states back to `FPAudioCombineData`.

#### FP Audio Combine Tool - Clip Controls

* `Track Color` assigns a visual color per clip; new clips get generated colors automatically.
* `Clip Gain` adjusts per-clip level before mixing and is reflected in the waveform height and gain bar.
* `+ Fade In` and `+ Fade Out` add non-destructive fades to a clip. Fade duration and fade curve power are shown in the waveform and applied to preview and export.
* `Locked` prevents editing, dragging, reordering, removing, nudging, and auto-layout movement for that row.
* `Muted` keeps a clip visible in the editor but excludes it from preview and export.
* The overview and row waveforms draw muted clips dimmed and locked clips with a lock-style highlight.
* `Auto` lays out unlocked clips in sequence using `Default Gap (sec)`.
* `x Clear` clears the current stack and export bookends after a warning confirmation. It does not delete saved mix data assets.
* `Set Export Start {` and `Set Export End }` drop export bookends. Preview/export trims outside those bookends until they are removed or overwritten.
* `Normalize if mix clips` keeps the final combined output from clipping when overlapping or loud clips exceed full scale.

### FP Header

FP Header is an editor-only hierarchy organization tool for Unity scenes. It lets you create disabled, all-caps GameObjects that act like visual section headers in the standard Unity Hierarchy without forcing the grouped objects into a parent-child transform relationship. This is useful when you want the readability and collapse behavior of folders, but you do not want to change transform inheritance or scene structure.

A header is treated as valid when the GameObject name is all caps, the object is inactive, and it has no children. Objects that appear after that header in the same sibling scope are treated as part of the section until the next valid header is found.

#### Header Tool - How To Use It

1. Create or identify an `FP_HHeaderData` asset.
2. Add the header names you want in the asset's `Headers` list and optionally assign colors and icons.
3. Either right click the `FP_HHeaderData` asset and use `Assets/FuzzPhyte/Header/Create Headers`, or open `FuzzPhyte/Header/Header Options` and press `Create Headers From Data`.
4. In the Hierarchy, use the custom foldout on the header row to expand or collapse the section.
5. If the Scene mesh picker is enabled, clicking an object under a collapsed header in the Scene view will expand the owning header and select that object.

You can also use the `Header Options` window to apply the visual style from an `FP_HHeaderData` asset without creating new header GameObjects.

#### Shared Icons, Styles, and Recovery

Header Options stores the Alt-click palette's ordered texture GUIDs and each saved scene's selected style in `ProjectSettings/FPHeaderSettings.json`. Keep this file in the **host project's** version control alongside icon textures, style assets, saved scenes, and their original Unity-generated `.meta` files. This project-owned file survives FP Utility package updates and different checkout locations. New **Save Headers** assets go to `Assets/_FPUtility/HeaderStyles`; keep custom icons and styles outside the installed FP Utility package. Moving existing assets through Unity preserves their GUIDs.

The first palette load migrates local EditorPrefs when no shared file exists. Scene styles migrate when read, using scene GUIDs instead of names. Local preferences remain available for recovery. Missing icon GUIDs are retained during add, remove, and reorder operations, and Header Options lists unresolved icons/styles. Restoring the original assets with their `.meta` files reconnects those references; recreating images without their original metadata does not.

To recover from the original machine:

1. Install this version of FP Utility there and open the original project at its original location. Save any scene edits.
2. Open **FuzzPhyte > Header > Header Options** and press **Recover This Machine's Legacy Settings**. Recovery merges the local palette and scene style selections without replacing existing shared choices. Old style preferences used scene names; scenes with duplicate names are skipped and should have their style applied individually.
3. Press **Export Settings & Assets...**. Keep the JSON file and its companion `.unitypackage` together. The package contains available palette textures, selected styles, and the styles' textures, including their Unity metadata. Install FP Utility on the destination first; a normal icon/style transfer leaves package scripts out. Unresolved references remain in the JSON. If there are no available assets, only JSON is produced.
4. On the destination, import the `.unitypackage` through **Assets > Import Package > Custom Package**, review its asset list, then press **Merge Transferred Settings...** and select the JSON. Existing destination scene choices and palette order take priority; additional entries append. Use **Refresh Shared Settings** after restoring assets or pulling project changes.
5. Commit the host project's settings and assets so other users receive them normally.

Enable **Include Saved Scenes In Export** only when scene files also need transferring: it exports all saved scenes under `Assets` and their dependencies and can be large. Native GameObject icon assignments live in saved scenes, so transferring only palette settings does not transfer those assignments. Existing scenes in a shared project can instead sync through version control. Unsaved scenes must be saved before their style selection can be shared.

Writes retain the previous settings as `FPHeaderSettings.json.bak` and use a temporary file before replacement. Only the `.json` belongs in version control; ignore the `.bak` and `.tmp` companions. Unsupported or corrupt settings are reported and preserved rather than overwritten. Foldout state, hidden-object state, and editor preference toggles remain local user preferences.

#### Header Tool - Menu Options

* `FuzzPhyte/Header/Enable FP_HHeader`
  * Enables or disables the header system for the active scene.
* `FuzzPhyte/Header/Enable Scene Mesh Picker`
  * Enables or disables the Scene view mesh-picking cache used to select objects that belong to collapsed headers.
* `FuzzPhyte/Header/Header Options`
  * Opens the editor window for assigning an `FP_HHeaderData` asset, applying its style, or creating headers from it.
* `Assets/FuzzPhyte/Header/Create Headers`
  * Creates header GameObjects from the selected `FP_HHeaderData` asset.
* `Assets/FuzzPhyte/Header/Save Headers`
  * Saves the current header setup and style values into a new `FP_HHeaderData` asset.
* `GameObject/FuzzPhyte/Header/Expand Z Sections`
  * Expands all detected headers in the current scene.
* `GameObject/FuzzPhyte/Header/Collapse Z Sections`
  * Collapses all detected headers in the current scene.

#### Hierarchy Compatibility

FP Header supports both Unity's classic Hierarchy and the Unity 6000.6 New Hierarchy. The classic window continues to use Unity's IMGUI hierarchy callback, while Unity 6000.6 and newer use the public UI Toolkit `HierarchyWindow.BindViewItem` API. Both paths use the same header detection, colors, foldout state, section visibility, and select-section behavior. In the New Hierarchy, the FP foldout and select-section controls are placed immediately before the header name.

In the New Hierarchy, FP Header backgrounds sit behind the text and controls and yield to Unity's native ping and selection highlights. Header icons remain at full opacity even though header GameObjects are intentionally inactive. Ordinary rows retain Unity's own styling.

Selecting a scene object opens every closed FP Header section containing it, including sections around its ancestors. Unrelated sections remain closed, and already-open sections are unchanged. Clicking a scene-object reference in an Inspector also reveals its containing sections and replays the ping after the hierarchy refreshes, preserving the current selection. This supports UI Toolkit ObjectFields and standard IMGUI serialized reference fields; object-picker buttons and Project assets are unaffected. Custom IMGUI fields drawn without serialized property callbacks and direct script calls to `PingObject` are not intercepted.

#### Hierarchy Icon Overrides

The Header Options window also provides a native Hierarchy Icon Override workflow for ordinary scene GameObjects. This uses Unity's per-GameObject custom icon data rather than drawing an additional FP overlay in the Hierarchy Name column. FP Header objects are always excluded, so their existing foldout, selection, and styling behavior remains unchanged.

1. Open `FuzzPhyte/Header/Header Options` and select one or more ordinary scene GameObjects.
2. Assign an imported `Texture2D` to `Icon Override`, or use `Import Icon...` to copy an image into a project-owned location under `Assets`.
3. Click `Add Icon Override To Palette` to add the current texture, or multi-select textures in the Project window and click `Add Selected Icons To Palette`. You can also drag multiple Project textures onto the palette's drop area. This works with the icons copied to `Assets/Gizmos/FP` by `Move Icon Assets`. Bulk additions append new icons without changing the existing order and skip duplicates and non-texture items. Icons imported with `Import Icon...` are added to the palette automatically. For external images, import them into the Project window first before adding them in bulk.
4. Expand or collapse `Alt-Click Palette` as needed. Drag palette rows to control the icon order used by the popup, click an icon to make it the current override, or use `Remove` to take it out of the palette.
5. Leave `Include Children (Recursive)` disabled to affect only the explicitly selected GameObjects. Enable it when inactive and active descendants should also receive the icon.
6. Click `Apply To Selected`. Use `Clear Selected Icons` to restore Unity's automatic component or type icon.

For the quick workflow, hold `Alt` and left-click an ordinary GameObject in either the classic or New Hierarchy. The popup displays the icons in the Header Options `Alt-Click Palette`; choose one to apply it or use `Clear Icon`. Alt-click always affects only the clicked GameObject, never its children, and valid FP Header objects do not open the palette.

Apply and clear operations support Unity Undo and mark each affected scene dirty. Project assets and valid FP Header objects are skipped. Custom GameObject icons are serialized with the scene; imported icon textures must remain available in the project. Palette membership and ordering are stored locally per project in `EditorPrefs` using asset GUIDs, so they survive editor reloads but are not shared through source control.

When FP Utility is installed through Unity Package Manager, use `FuzzPhyte/Utility/Editor/Gizmos/Move Icon Assets` to copy the package's texture assets from both `Editor/Gizmos` and `Editor/Icons` into `Assets/Gizmos/FP`. Existing project assets with the same filename are preserved. The command is disabled for an `Assets/FP_Utility` source checkout because the package-only copy is not needed there.

References: [Unity 6.5 New Hierarchy window](https://docs.unity3d.com/6000.5/Documentation/Manual/new-hierarchy.html), [Unity 6.6 `HierarchyWindow.BindViewItem`](https://docs.unity3d.com/6000.6/Documentation/ScriptReference/Unity.Hierarchy.Editor.HierarchyWindow.BindViewItem.html), and [Unity 6.6 `EditorGUIUtility.SetIconForObject`](https://docs.unity3d.com/6000.6/Documentation/ScriptReference/EditorGUIUtility.SetIconForObject.html).

### FP Scene Asset Tool

FP Scene Asset Tool is an editor window that scans the active scene and builds a reference list of the external assets used by that scene. It is intended to help you audit scene dependencies such as materials, meshes, textures, audio clips, prefab assets, animation assets, ScriptableObjects, fonts, and other referenced content so you can spot misplaced project references, redundant assets, or content coming from the wrong part of the project.

The tool deduplicates assets by path, groups them by detected type, tracks which scene GameObjects reference each asset, and marks package or built-in dependencies as non-selectable so you can focus on project content you actually control.

#### Scene Asset Tool - How To Use It

1. Open the window from `FuzzPhyte/Utility/Scene/Asset Tool`.
2. Click `Scan Scene for Assets` to collect all asset dependencies for the active scene.
3. Review the counters at the top of the window for total, selectable, and currently selected assets.
4. Use the type toggles and `Select By Checked Types` to bulk-select categories.
5. Use the `Search` field to filter by asset name or asset path.
6. Use `Object` to select and ping the scene objects that reference the asset.
7. Use `Ping` to ping and select the asset itself in the Project view.
8. Optionally export the current results with `Save to JSON` for manual searching outside the window.

The tool also supports moving selected project assets into a destination folder. This can be useful when organizing content after an audit, but it should be used carefully because it changes asset locations in the project.

#### Bulk Texture Import Settings

When selected scene assets include textures, the tool displays a `Texture Import Settings` panel. Use this panel to set a shared max texture size for the selected Texture2D and Sprite-backed assets.

The change is applied to both the texture importer's default max size and the active build target platform override. The panel displays the active build target so you can confirm which platform override will be changed before applying the batch update. Use `Undo Last Max Size Change` to restore the previous default and platform-specific values from the last texture batch operation.

#### Bulk Audio Import Settings

When selected scene assets include AudioClip assets, the tool displays an `Audio Import Settings` panel. Use this panel to batch set load type, preload audio data, load in background, compression format, and quality for the selected audio importers.

The change is applied to the audio importer's default sample settings and the active build target platform override where supported. Use `Undo Last Audio Change` to restore the previous default settings, load-in-background value, and platform override state from the last audio batch operation.

#### Scene Asset Tool - Menu & Window Actions

* `FuzzPhyte/Utility/Scene/Asset Tool`
  * Opens the `FP Scene Asset Tool` editor window.
* `Scan Scene for Assets`
  * Scans the active scene and builds the asset reference list.
* `Select All` and `Unselect All`
  * Bulk-toggle selectable assets in the results list.
* `Select By Checked Types`
  * Selects assets that match the enabled type filters.
* `Search`
  * Filters the scanned results by asset name or asset path.
* `Object`
  * Selects and pings the scene object or objects that reference the listed asset.
* `Ping`
  * Pings the underlying asset in the Project window and makes it the active selection.
* `Save to JSON`
  * Dumps the scanned asset list to a JSON file under `Assets/_FPUtility` by default.

### FP Action-Event Scanner

FP Action-Event Scanner is an editor-only package audit window for finding C# `event`, `delegate`, and `Action` declarations or usages across FuzzPhyte package folders. It is intended as an internal package-maintenance tool when you need a quick map of where event-style communication is happening across `FP_` packages.

The scanner builds its package filter list from top-level folders under `Assets` whose names start with `FP_`. Enabled packages are scanned recursively for `.cs` files, and matching lines are grouped first by package and then by script path. Packages with scanner hits are highlighted in green in the filter list.

#### Action-Event Scanner - How To Use It

1. Open the window from `FuzzPhyte/Utility/Editor/Action-Event Scanner`.
2. Use `Open File With` to choose the default app, Visual Studio, VS Code, or JetBrains Rider for result links.
3. Toggle package filters to control which `FP_` folders are included in the scan.
4. Use `Select All` or `Deselect All` to quickly change all package filters.
5. Click `Rescan Project` after changing filters or after code changes.
6. Click a script path in the results list to open that file in the selected editor.
7. Use `Export Results to File` to save the grouped results as a Markdown report.

#### Action-Event Scanner - Menu & Window Actions

* `FuzzPhyte/Utility/Editor/Action-Event Scanner`
  * Opens the `FP Action-Event Scanner` editor window.
* `Open File With`
  * Chooses how clicked result files are opened: default app, Visual Studio, VS Code, or JetBrains Rider.
* `Select All` and `Deselect All`
  * Bulk-toggle all discovered `FP_` package filters.
* `Rescan Project`
  * Searches enabled package folders for matching `event`, `delegate`, and `Action` lines.
* `Export Results to File`
  * Writes the grouped scan results to a Markdown file with file links and line numbers.

### FP Asset Tracer

Open **FuzzPhyte > Utility > Editor > Debug > Asset Tracer**, or right-click a Project asset and choose **FuzzPhyte > Utility > Editor > Debug > Asset Tracer**.

1. Drag any saved asset into **Target asset**, or select it in the Project browser and click **Use Selection**.
2. Optionally include package assets as search candidates. By default the scan covers all imported assets under `Assets/`.
3. Click **Search References**. Scanning runs in cancellable Editor update steps.
4. Filter results by path. Turn off **Show indirect references** to see only immediate users.
5. **Select / Ping** locates the result in the Project browser. **Details** shows one shortest dependency chain, serialized property paths, component hierarchy names, and material texture slots where exposed. **Copy Paths** copies all filtered results, across pages.

Direct means the asset file depends on the target file. Indirect means it depends on another asset that eventually uses the target. Example: prefab → material → texture. The implementation reverses Unity's direct [AssetDatabase.GetDependencies](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AssetDatabase.GetDependencies.html) relationships and handles cycles.

#### Asset Tracer - Exact References and Limitations

- AssetDatabase dependencies are file-level. A sprite or embedded material can share a file with other objects. Details explicitly distinguish the exact selected object from another object in the same file; file-level results alone are not proof of sub-asset usage.
- Scene details read saved text and show source line numbers, YAML document IDs, and nearby fields, including prefab override `propertyPath` entries. They do not open or change scenes. Binary scenes and importer-managed dependencies might have no readable field detail.
- Prefab and material details inspect imported objects without saving changes. Inherited or importer-managed dependencies might not expose a serialized object-reference field.
- Runtime Resources/Addressables/string lookups, arbitrary GUID strings in custom data, and unsaved changes are outside this dependency scan. A zero result is not a safe-deletion guarantee.
- Results are a snapshot. Asset changes invalidate the status; rescan after edits, imports, or package changes. Cancelled scans are incomplete. The Packages option controls referring assets; project assets can still refer to a package target with that option off.

The tool belongs to the existing Editor-only `com.fuzzphyte.utility.editor` assembly and adds no package dependencies. Searching and reviewing do not change target assets, prefabs, or scenes. Cleanup is a separate explicit action.

#### Asset Tracer - Review and Cleanup

After a complete scan, click **Review Real Uses / Missing-Prefab Overrides**. This checks every direct result, including results hidden by the path filter. It groups missing source prefab GUIDs and distinguishes files containing only orphan override records from other/unresolved uses. A matching GUID on a material, a normal component field, an unrecognized serialization layout, or an importer dependency prevents the tool from declaring that all saved direct uses are orphan records. Packages outside the selected scope and runtime/unsaved references remain unverified.

Each reviewed result offers:

- **Review Cleanup Details**: readable prefab/asset names alongside missing source GUIDs, instance and target fileIDs, and property paths.
- **Open Scene for Unity Override Cleanup**: opens the scene additively. It does not close or save existing scenes.
- **Unity: Remove Unused Overrides**: calls `PrefabUtility.RemoveUnusedOverrides` with `InteractionMode.UserAction` on loaded prefab roots whose modifications reference the selected object. Unity removes all unused overrides on those roots, including unrelated unused fields, while preserving valid overrides. Review the confirmation, use Undo if needed, and save the scene explicitly. This is not guaranteed to remove records for a completely deleted prefab.
- **Remove Missing-Prefab Reference Overrides**: a separate fallback for closed text scenes/prefabs. Confirm the source prefabs were intentionally deleted. It removes only standard four-line object-reference modifications pointing to the selected asset whose target prefab GUID matches a missing source prefab. It leaves all other overrides and the missing instance itself intact. Other surviving data might still require separate review.

The fallback rechecks source availability, file contents, loaded scene/prefab stages, and version-control editability immediately before writing. It refuses package assets. A byte-for-byte backup and restore instructions are stored under `Library/FP_Utility/AssetTracerCleanup/<unique-id>/` before changing the file. The fallback has no Unity Undo: restore through version control or copy the backup over the original with the scene/prefab closed, then refresh Unity. Keep the backup if clearing Library.

Cleanup confirmation appears inside the tracer: review the proposed change, then click **Confirm and Run Cleanup** or **Cancel Cleanup**. It does not rely on modal dialogs, which may be logged/dismissed by an automated Editor. A confirmation prompt alone is not evidence of a completed operation; the outcome and backup path appear in the window.

After successful closed-asset cleanup, the tracer waits for imports to settle, rescans, and reruns the reference audit automatically. For native cleanup that dirties a scene, it waits for you to save that scene before refreshing saved-reference results. It never saves your scene automatically. **Search References** remains available for a manual refresh.

Review remaining dependencies before concluding there are no saved uses. Lighting data is never edited; its indirect reference disappears only if Unity's refreshed dependency chain no longer reaches the texture. The tool never deletes the selected asset and never declares runtime-safe deletion.

Reference details also resolve saved GameObject names for component fields and source GameObject/component names for prefab overrides when available. Saved instance name overrides are listed separately because an instance can contain several renamed objects. Deleted prefab sources use their last known asset path when Unity still has it; unavailable names are explicitly labelled rather than inferred. GUIDs, fileIDs, raw serialized context, and scene line numbers remain available. Inspecting these names does not open or modify the scene. Click **Details** or **Review Cleanup Details** again to regenerate an already displayed report.

### FP Contribution Validator

FP Contribution Validator is an editor-only review workspace for checking student, contractor, and external Unity contributions before they are merged into a FuzzPhyte package. Open it from `FuzzPhyte/Utility/Editor/Testing/Contribution Validator`.

Choose any imported Unity folder as the validation root, then enable only the checks that apply to the contribution. The first release includes checks for naming and type/file alignment, assembly definitions, namespaces and FuzzPhyte `using` placement, configured script headers, Runtime-to-Editor API leaks, `GetInstanceID()` usage, and generated repository content.

The validator can inspect every eligible file or select a reproducible random subset. Random selection uses an editable seed, while `package.json`, assembly definitions, assembly references, and repository-junk candidates are always included. Results remain in the window and are grouped by rule with pass, warning, failure, or manual-review status. Findings can open source files at the reported line, select assets, or export to a Markdown report.

#### Script Header Integration

Header validation uses the same configured header and parsing behavior as `FPScriptHeaderEditorWindow`. Use `Fix Headers` to open the existing Script Header Editor with failed scripts preloaded. Header replacement continues to preserve source encoding and line endings, skip unchanged files when requested, and write recoverable backups. A non-FuzzPhyte copyright header is reported for manual review instead of being treated as safe for automatic replacement.

#### Sample Promotion

The `Sample Promotion` section moves an imported staging sample into the selected package's `Samples~` folder and adds or updates its `displayName`, `description`, and `path` entry in `package.json`.

Promotion is available only when the exact staging root has a current validation report with no failures. The tool fingerprints the eligible staging files and rejects promotion if they changed after validation. Before moving anything, use `Preview Changes` to inspect the source, destination, and manifest values. Promotion requires confirmation, creates a manifest backup under `Library/FP_Utility/ContributionValidationBackups`, preserves existing metadata, verifies the new manifest entry, and automatically restores the source and manifest if the transaction fails. `Roll Back Last Promotion` restores the last successful staging move while its backup remains available.

Selecting a **Staging Folder** enables **Sample Assembly Portability** checks during validation. Every C# script in that folder is checked, regardless of random sampling or include filters. A sample must carry its own assembly definitions; assembly references may target definitions inside the same sample by name or GUID. Inherited parent assemblies, ambiguous boundaries, and external assembly-reference targets block promotion. Ordinary runtime dependency references in the sample assembly definition remain supported.

Promotion repeats this preflight even when called through automation, and is blocked while Unity imports or compiles or reports compiler errors. The check observes current Editor compilation state; it does not initiate a fresh build, infer C# dependencies, or prove clean consumer import or runtime behavior. After moving scripts into staging, refresh and compile in Unity before validating and promoting.
Static validation is read-only. Header repair and sample promotion are separate explicit actions.

## Software Architecture

FP_Utility has a core data class for ScriptableObjects called FP_Data. This is heavily used for all generic data classes and in other packages there could be further extension of this for generic ScriptableObjects that need a sort of UniqueID. There are additional sub-folders by domain areas. For example, there is a simple IK manager script located in the FuzzPhyte.Utility.Animation namespace. Some of these sub-folders contain their own domain assembly. There are then sections broken up by Scene asset(s), tools for Audio & Video, and other static/instance utility classes for conversions, enums, states, etc.

### Ways to Extend

Please see the [contributing](./CONTRIBUTING.md) file for more information.

## Contributors

Thank you to [@AustinKazooie](https://github.com/AustinKazooie), FP_Utility's first
external contributor, for the Label Display system and sample in
[PR #2](https://github.com/JShull/FP_Utility/pull/2). Their contribution adds
JSON-driven dialogue labels with themed text and images, plus a sample others
can learn from.

## Dependencies

Please see the [package.json](./package.json) file for more information.

## License Notes

See [LICENSE.md](LICENSE.md) for details

## Contact

* [John Shull](mailto:JShull@fuzzphyte.com)

### Additional Notes

* Audio Files in the samples came from [FreeSound.org](https://freesound.org/)

Mesh Vertex Painter: **Surface Preview** selects Shaded (default), Faceted, or Flat Color rendering in the tool viewport. Shading helps distinguish surface depth while retaining vertex/edge overlays and dimmed graph backgrounds. This is a preview setting; source meshes and materials are unchanged.

For dense vegetation meshes, use **Preview Point Limit** (default 2,000 dots per mesh per overlay). It samples display dots only; all vertices remain paintable and saved. Brush drags save accumulated selections on mouse release, focus loss, or window close instead of rebuilding serialized records on every drag event. Lasso and initial clicks still save immediately. Use Shaded mode with Draw Edges off for a less crowded view.

Mesh Vertex Painter **Draw Edges** uses cached, complete triangle edges with depth testing against the shaded surface. Hidden edges are occluded instead of drawn through the mesh. Readable source geometry is required; project changes and Use Selection refresh the edge cache.
