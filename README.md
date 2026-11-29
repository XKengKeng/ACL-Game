# ACL Game — PULSE / Math Rhythm

## Capstone prototype

Pulse tests whether a player can solve a math problem and play its answer on the beat while a song keeps playing. The submission demonstrates three features: synchronized four-lane rhythm play, timed math choices, and an end-of-song answer review.

Download [Pulse-Capstone-Prototype.zip from the capstone release](https://github.com/XKengKeng/ACL-Game/releases/tag/capstone-prototype). Extract the entire ZIP, open `Windows/Pulse.exe`, then choose **Tutorial**. The 64-bit player runs directly with its adjacent data files. The editable Unity project is the folder containing this README. The technical report is `Technical-Documentation.pdf`.

### Try it in under a minute

1. Press **1** at level select. The 20-second tutorial starts after a short lead-in.
2. Tap **D** at the first note. Hold **J** when the long pink note reaches the line. The diamonds disappear as the tail approaches. Keep holding until the bright cap reaches the line. Hold **K** before the next diamond note arrives.
3. For **2 + 3**, tap **F** when the **5** reaches the line. Let the second question pass so you can inspect a missed answer.
4. At results, select **Review answers**. It opens on the missed question. Select **Previous** to inspect the first question, then **Results** and **Retry** to try the same chart again.

To see the main math bank, choose **Basic**, pick a rhythm difficulty and a math subject, then select **Play**. **Normal** includes holds. Tutorial, Basic, and Orbit use generated audio and are fully playable in the submission. The optional Intergalactic Bound chart activates when its separate local recording is present.

## Open the project
1. Clone or download this repository. If downloading a ZIP, extract it first.
2. In Unity Hub, select **Add > Add project from disk** and choose the repository folder containing `Assets`, `Packages`, and `ProjectSettings`.
3. Open with **Unity 6000.6.3f1** and let Unity import the packages and assets.
4. Open `Assets/Scenes/RhythmPrototype.unity` and press **Play**.

Unity creates `Library`, `Temp`, `Logs`, and `UserSettings` locally. These generated folders are excluded from Git.

See [How to Play](PLAYING.md) for a quick gameplay and audio calibration guide.

## Team contributions
`Math_Question_Generator/` contains the team's C++ generator, question-bank reader, and generated `questions.csv`. Unity loads its bundled copy from `Assets/Resources/LinearEquations.csv`. After regenerating the bank, copy the CSV to that asset. The Unity validation checks that both copies match and that the supplied answers solve the equations.

Pull the latest changes before editing. Commit project assets together with their `.meta` files, including `Packages` and `ProjectSettings` changes when needed.

## Levels
- **1 / Tutorial**: 20 seconds at 96 BPM. Learn taps, holds, drag notes, and math with two practice questions.
- **2 / Basic** plays at 128 BPM for two minutes.
- **3 / Orbit** plays at 144 BPM for two minutes.
- **4 / Intergalactic Bound** plays at 140 BPM for 3:31 with the local full-length recording. The level uses the local 31-second preview if only that clip is available.

Each song offers five rhythm charts. Easy uses spaced taps, Normal adds holds and offbeats, and Hard uses eighth-note runs. Expert adds two-key chords and short sixteenth-note bursts. Master targets roughly level 29 with sustained sixteenth-note streams and chord accents. Use D/F/J/K for chords. Standard keeps the lanes fixed. Orbital rotates and splits the lanes with the same note chart on any difficulty.

Choose Algebra or Geometry and set your comfort with that subject. Algebra uses the team's equation bank. Geometry progresses from perimeters to areas and angles, then to finding missing lengths. Rhythm and lane mode are remembered per song and comfort per subject during the session.

Basic and Orbit draw ten questions, with six seconds to read each prompt. Intergalactic Bound draws nine questions in the full song and one in the preview, with four seconds to read each. Hit the matching numbered note at the line. Retry repeats the same questions and lanes. Starting the song again from setup draws a new set.

## Controls
- **D / F / J / K** or **click a lane**: hit a note as it reaches the line.
- **Hold ribbons**: keep the key or mouse button pressed as the diamonds count down. A bright release flash confirms a completed hold.
- **Diamond notes**: hold the lane before the note reaches the line.
- **A** toggles autoplay, **R** retries, and **Esc** opens Levels.
- **M** mutes sound, **V** reduces motion, and **C** opens audio sync.

Correct hits earn up to 1,000 points. A wrong answer costs 500 points and breaks your combo. Misses and early hold releases cost 250 points. Extra off-beat taps cost 100 points. The score floors at zero.

## Source
- `Assets/Scripts/RhythmGamePrototype.cs`: menu, visual tracks, mouse/keyboard input, scoring, feedback.
- `Assets/Scripts/VisualMotion.cs`: musical-time motion poses, smooth transitions, reduced motion, gesture types.
- `Assets/Scripts/MathLesson.cs`: question-bank loading, math choices, worked solutions and per-run answer state.
- `Assets/Scripts/RhythmChart.cs`: expands rhythm patterns and reserves space to read each question.
- `Assets/Scripts/RhythmClock.cs`: interpolates the DSP clock between audio blocks.
- `Assets/Scripts/RhythmVisualPool.cs`: reuses visual objects and animates holds from the song time.
- `Assets/Scripts/RhythmPresentation.cs`: results, answer review and screen transitions.
- `Assets/Scripts/HoldTracker.cs`: hold lifecycle.
- `Assets/Scripts/PulseAudio.cs`: generated percussion, melody, and interaction sounds on the DSP clock.
- `Assets/Editor/RhythmValidation.cs`: automated gameplay, math, audio, gesture, and motion checks.
- `Assets/Editor/VisualPreview.cs`: Tools > Pulse > Preview Orbit captures an autoplay run and returns to the menu.

## Verification
With the project closed in the editor, open PowerShell in this folder and run the command below. Adjust the Unity path for a custom installation. The log contains `VISUAL RHYTHM VALIDATION PASSED` on success.

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.6.3f1\Editor\Unity.exe' -batchmode -nographics -projectPath "$PWD" -executeMethod RhythmValidation.Run -logFile "$PWD\validation.log" | Out-Null
```

To rebuild the executable, install **Windows Build Support (Mono)** for this editor and select **Tools > Pulse > Build Windows Player**. Unity writes `Builds/Windows/Pulse.exe`.

## Audio synchronization update
The original levels render their backing tracks into 44.1 kHz PCM clips before playback. Each percussion hit, melody note, and judgment cue is placed at its exact sample index. All levels schedule a single clip against the same DSP origin used by note positions and judgments.

Press **C** or click **AUDIO SYNC** on level selection. Listen to the 100 BPM count-in, then tap **Space** with the clicks eight times. The median timing offset rejects outliers and estimates device/input latency. Use **Left / Right** to adjust the flash by 5 ms, or use **[ / ]** during a song. A positive offset delays both the note visuals and hit timing. **Save / Back** or **Esc** saves the setting and returns to level selection.

The device-specific offset starts at zero. Automated tests check sample positions, shared DSP origin, cue placement for every note/tail, bounded audio samples, median calibration, and the offset direction. A human calibration on the actual audio device is still needed to measure that device's output delay.
