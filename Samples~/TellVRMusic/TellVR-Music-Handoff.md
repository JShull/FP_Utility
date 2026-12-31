# TellVR vertical music integration

Agent handoff for TVMeta, Unity 6000.7.0f1. The sample is implemented in FP_Utility. Production lesson wiring, the new mixer and headset validation are still work for the TellVR project.

## Start here

> Integrate one pilot scene using the TellVR Music sample from the updated FP_Utility. Start with S1S6_Kitchen, then compare F1S6_Fix. Use the dedicated vertical music mixer branch. Inventory existing music callbacks first, preserve other UnityEvent listeners, radio and narrative audio, and validate each entry, dialogue, restart and exit path before copying the setup. Keep the legacy player available for simpler scenes. Follow the scene cue sheet and report tested behavior separately from proposed wiring.

[Scene cue sheet for all 49 entries](Scene-cues.md) covers 47 lessons plus practice and sandbox. The keys come from the TellVR overview and scene briefs. The trigger choices are implementation suggestions. Treat learner actions, dialogue and objective events as authoritative. The music must never advance a lesson.

## Get the right code

1. Verify the resolved `com.fuzzphyte.utility` includes `FPMusicPlayer`, `FPMusicComposition` and the **TellVR Music** sample. The inspected TVMeta manifest pins `76d7ddf`, which predates these changes. Use an approved updated revision or a local package reference for testing. Avoid editing PackageCache.
2. Import **TellVR Music** from Package Manager and open `TellVRMusic.unity` in isolation. For an embedded checkout under Assets, copy the contents of `Samples~/TellVRMusic` once into a visible Assets folder, retaining the Unity-generated metadata. Avoid duplicate copies with the same GUIDs.
3. Rehearse both routes. Try **Begin dialogue**, change the milestone while dialogue is active, then **End dialogue**. Repeat with **Listen** enabled. The lesson score should remain silent until listening ends.
4. In a pilot lesson, instantiate [TellVRMusicDirector.prefab](TellVRMusicDirector.prefab) only. The demo camera, AudioListener and desktop GUI belong to the rehearsal scene. The existing XR rig supplies the production listener.
5. Choose **Keep only this scene's cue** on the director instance for a single-scene pilot. This matches the exact scene name and records an Undo operation. Keep the full catalog on the original prefab. For a renamed lesson, select the matching entry manually and call `BeginScene` with its original cue ID.

## Try the optional instruments

In rehearsal, play a cue and switch from **Original** to **Subtle** (30%) or **Featured** (70%). Use the instrument slider for finer control. The meter shows the audible gain after fades, speech protection and master level. The slider shows the requested gain. Changes start on the next beat and fade over one beat, about 0.63 seconds at 95.5 BPM. **Original** removes just this part. Leave the other controls untouched for a direct comparison.

| Section | Anna · Accordion | Alex · Spanish Guitar |
| --- | --- | --- |
| Home | Long notes answering the keyboard | Short plucked responses above the existing Guitar |
| Journey | A moving line with rests | Rolling arpeggios |
| Festival | Short chords on beats two and four under a higher line | Syncopated strums and quick fills |

For a pilot, try calling `TellVRMusicDirector.SetVariation(0.3f)` after a successful interaction and `SetVariation(0f)` on reset. Reserve the featured level for a wordless beat such as the last firework. All seven presets start with this part silent. The director carries the selected level through its milestones and cue changes, including between languages. `StopScore()` clears it. Both dialogue and listening fade the extra part to silence, then restore the selection when released.

Use the director's `SetState(string)` to preserve the selection. Calling the player directly applies the stored preset, including zero for this layer. After a direct `QueueNext` switch, reselect the matching director cue before adjusting the instrument. Use the **Detail** mixer group if individual layer routing is enabled. The original Spanish **Guitar** remains independently controllable.

## Dedicated vertical music mixer

Create or use the new mixer branch reserved for layered music. The group names below are proposals. Keep other players and channels on their present routing.

```text
VerticalMusic (AudioMixer)
  Master
    Score                 overall learner level
      Bed                 sustained harmony
      Motion              bass and rhythm
      Detail              sparse melodic figures
```

1. Start with **Score** assigned to **FPMusicPlayer → Output**. The sample leaves Output empty so there is no dependency on a TellVR asset. Empty layer outputs inherit this value. Stingers follow the player output.
2. To control families separately, assign each layer's **Output** to a child group under Score. Make TellVR-owned copies of compositions for project-specific routing. Update the director references to those copies. A nonempty layer output overrides the player output.
3. Use one owner for the learner's master music setting. If a slider is needed, expose Score attenuation as `VerticalMusicDb`. Apply the saved value from Start or a later settings callback. Check the bool returned by `SetFloat`. Keep the speech and listening controls on the player so returning from a conversation respects the user's current fader.
4. Start with the sample's Master Level of 0.48 and child faders at unity. Adjust against actual speech and effects on device. Avoid simultaneous full-score ducking by the player and a mixer snapshot. Keep radio, spoken examples, answer playback, UI cues and in-world instruments outside this branch.

```csharp
// level is a normalized 0–1 user setting. mixer is the new AudioMixer.
float gain = Mathf.Clamp01(level);
float decibels = gain <= 0.0001f ? -80f : 20f * Mathf.Log10(gain);
if (!mixer.SetFloat("VerticalMusicDb", decibels))
    Debug.LogWarning("Expose the Score attenuation as VerticalMusicDb.");
```

## Wire a scene

1. Check existing scene and prefab overrides for `FP_MusicManager`, auto-playing AudioSources, `PlayTrackFade`, delayed events, Signal Receivers and Timeline clips. Both `S1S6_Kitchen` and `S2S1_Sevilla` already serialize two legacy fade calls. The French house also has several. Record the targets and arguments before switching any of them.
2. Choose a single entry path. For an exact scene match, enable **Use Scene Name** on the director. For a delayed start, leave that off and bind `TVModuleManager.OnSceneStartDelayedEvent` to `TellVRMusicDirector.BeginScene(string)` with the exact ID. Leave the player's **Play On Start** off. An existing Timeline music-start signal can serve as the entry event instead.
3. Disconnect only the legacy callbacks that start the replaced background bed. Keep their other listeners. The original `FP_MusicManager` and `FP_MusicTrack` continue to support full tracks, A/B fades and random selection independently. Check persistence and both branches of scene reload for overlapping music.
4. Bind the chosen objective or interaction to `Milestone()`. Use `ReturnToOpening()` for an actual reset. Keep retry and partial-completion paths separate. Only bind `FinishedObjectivesUnity` to a musical resolution when the scene brief calls for one.
5. Use existing Timeline Signal Receivers or `TV_DialogueActionInvoker.DialogueActionEvent` to call the player methods below. Verify that the invoker actually receives a DialogueAction for that branch. Include skip, failure, cancellation, replay, restart and scene-exit hooks.
6. On final exit call `StopScore()` if the director may persist or be reused. It stops only its own voices and clears speech and listening flags. Prefer one scene-local instance unless a shared owner is explicitly required.

| Event | Receiver | Method |
| --- | --- | --- |
| Conversation, price, prompt or spoken item begins | Player | `BeginDialogue()` |
| Last utterance and learner response window end | Player | `EndDialogue()` |
| Instrument puzzle, radio or castanet imitation starts | Player | `BeginListening()` |
| Listening segment completes or is cancelled | Player | `EndListening()` |
| Activity changes arrangement | Director | `SetState(string)` |
| Change accordion or Spanish guitar gain | Director | `SetVariation(float)` from 0 to 1 |
| Add or remove one instrument | Player | `EnableLayer(string)` or `DisableLayer(string)` |
| Move to the next whole musical section | Player | `QueueNext(FPMusicComposition)` |
| Stop the vertical score on exit | Director | `StopScore()` |

Speech is a separate gain adjustment. The sample eases down over 450 ms and returns over 600 ms. For a known conversation, place the signal about 450 ms before the first line so the music reaches its dialogue level in time. Adjust Duck Seconds on FPMusicPlayer to change this lead time. Drums, guitar and keys fall away. The remaining parts retain only their configured Dialogue Level. Listening mode silences the score in 80 ms using Listening Mute Seconds. Neither control waits for the next bar. Both leave the stem clocks running and allow milestones to change underneath.

These are independent boolean switches. If overlapping conversations are possible, use one coordinator that counts active conversations or tracks their IDs. Call Begin on the first and End on the last. Do the same for concurrent listening tasks. A mismatched End from one producer can otherwise release another. QueueNext changes the score, so use it only where the director's current cue still makes sense or rebind the next scene explicitly.

## Pilot cues and exceptions

- **Spanish kitchen** — Use `S1S6_Kitchen` for the current scene. A legacy `S1M6_Kitchen` also exists. Map it explicitly only if that version is selected. Keep independent food and drink choices intact. Arrival runs under breakfast. Use Milestone for Focus at the phone ring and protect Andrea's call through the learner's response.
- **French breakfast** — Use `F1S6_Fix`. Apply the matching phone-call pattern for Hélène. Keep kitchen sounds and spoken responses clear. The next scene can start with Memory.
- **House and travel** — Use Welcome on finding Julien or Juan, then duck the introductions. Keep the metro short. In the AVE quiet car, change to Explore only on café success. Allow direct exit.
- **Carnaval and Feria** — Hold listening mode through the Palais instrument puzzle and Sevillanas imitation. For `S4S4_Activities`, wire FairMap, Carriage and CountCoins to the matching actions. Reserve Finale for the last actual firework. Duck each spoken color. Early exit must never fire Finale.
- **Practice** — Pair listening mode with `TVRadioMusic` playback and stop. Kayla Starlane and NOVA LÍNEA belong to the story. Their voices and songs are absent from these instrumental scores.

## Audio inventory and verification

The French source is *Postcards at First Light*. The Spanish source is *Windows on the Plaza*. Both are original Suno v6.1 instrumentals. Their measured grid is 95.5 BPM in 4/4, E-flat major. Each route has Home, Journey and Festival sections, each eight bars. The 28 original stems and six optional parts have 965,026 frames apiece at 48 kHz with short edge fades. The new parts were arranged separately for each section using tones from two additional Suno instrument recordings, accordion and nylon-string guitar. All six compositions expose Arrival, Explore, Motion, Focus, Memory, Welcome and Celebrate.

The full rehearsal references about 125 MiB of stereo PCM files before runtime decoding. A five- or six-layer cue uses roughly 18–22 MiB of WAV data. Check the Memory and Audio Profilers on Quest to verify what is resident, the real voice budget, and the effect of sample import settings. Muted layers still run. Keep decoded, preloaded clips with matching sample counts and rates for the first pilot.

- Confirm each cue reaches only the dedicated mixer branch. Move the Score fader while dialogue is active and verify the new setting survives release.
- Exercise both orders of dialogue and listening release, retries, missed interactions, radio exit, a paused lesson, scene restart and a direct exit.
- Listen through at least two loop wraps per section. Confirm no drifting, clicks, clipped transients or doubled music. Recheck after Android compression or sample-rate overrides.
- Run the FP_Utility music tests in Edit Mode and Play Mode. The optional scene tests require the corresponding imported samples. Desktop rehearsal verifies the sample. Production Timeline bindings, real dialogue balance, mixer levels and headset behavior require separate checks.
