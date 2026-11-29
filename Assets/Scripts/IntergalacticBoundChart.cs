using System;
using UnityEngine;

namespace RhythmMilestone
{
    public sealed partial class RhythmGamePrototype
    {
        const int IntergalacticLevel = 3;
        const string IntergalacticTitle = "Intergalactic Bound";
        const float IntergalacticBpm = 140f;
        // First downbeat in each local recording, measured from the audio.
        const float IntergalacticPreviewOffset = .213f;
        const float IntergalacticFullOffset = .087f;
        const float IntergalacticMathLead = 4f;
        static readonly int[] IntergalacticQuestionBars = { 5, 14, 31, 41, 54, 69, 81, 95, 117 };
        string[] intergalacticFullBars;
        AudioClip intergalacticAudio;
        bool intergalactic;
        float IntergalacticOffset => intergalacticFullBars == null ? IntergalacticPreviewOffset : IntergalacticFullOffset;

        // The four groups in each row are beats, with four sixteenths per beat.
        // 1–5 are minimum difficulty tiers. A is a strong beat with an Expert
        // chord, B is a Master chord on a Hard accent, and H is a Normal hold.
        // The bass attacks shape the chorus. Quieter sections follow vocal phrasing.
        static readonly string[] IntergalacticBars =
        {
            "2..4 ..2. .... 1.3.",
            "H..4 2.3. 1... 2.3.",
            "1..4 2.3. 1... 2...",
            "1... 2.34 2.3. 2.3.",
            "1..4 ..3. 2... 1.3.",
            "1... 2.34 2.3. 1.4.",
            "1..4 ..3. 2... 1...",
            "1..4 2.3. 2.3. ..3.",
            "1..4 2.3. 2..4 1.34",
            "A5.5 25.4 1.35 2.4B",
            "25.4 254B 15.4 A.45",
            "A5.5 25.4 1.35 2.4B",
            "25.4 254B 15.4 A.43",
            "A5.5 25.4 1.35 2.45",
            "25.4 254B 15.4 A.45",
            "A5.5 25B4 15.4 2B4B",
            "2..4 25.4 1.3. 2.34",
            "1..4 2.34 1.3. 2...",
        };

        void LoadIntergalactic()
        {
            var fullAudio = Resources.Load<AudioClip>("IntergalacticBoundFull");
            var fullChart = Resources.Load<TextAsset>("IntergalacticBoundFullChart");
            if (fullAudio != null && fullChart != null)
            {
                intergalacticFullBars = fullChart.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                intergalacticAudio = fullAudio;
            }
            else
            {
                intergalacticAudio = Resources.Load<AudioClip>("IntergalacticBoundPreview");
            }
        }

        string IntergalacticCardDescription()
        {
            if (intergalacticAudio == null) return "Local audio required";
            int seconds = Mathf.FloorToInt(intergalacticAudio.length);
            string version = intergalacticFullBars == null ? " preview" : "";
            return $"Yunosuke & CircusP feat. Hatsune Miku · {seconds/60}:{seconds%60:00}{version}";
        }

        float[] IntergalacticQuestionTimes()
        {
            float beat = 60f / IntergalacticBpm;
            return intergalacticFullBars == null
                ? new[] { IntergalacticPreviewOffset + 24 * beat }
                : Array.ConvertAll(IntergalacticQuestionBars, bar => IntergalacticFullOffset + bar * 4 * beat);
        }

        void AddIntergalacticChart()
        {
            int tier = (int)rhythm + 1;
            float step = 60f / IntergalacticBpm / 4;
            var bars = intergalacticFullBars ?? IntergalacticBars;
            for (int bar = 0; bar < bars.Length; bar++)
            {
                string slots = bars[bar].Replace(" ", "");
                for (int slot = 0; slot < slots.Length; slot++)
                {
                    char accent = slots[slot];
                    int minimum = accent == 'A' ? 1 : accent == 'H' ? 2 : accent == 'B' ? 3 : accent - '0';
                    if (accent == '.' || tier < minimum) continue;
                    int tick = bar * 16 + slot;
                    float time = IntergalacticOffset + tick * step;
                    float duration = accent == 'H' ? step * 3 : 0;
                    if (time < 0 || time + duration >= chartEnd - .35f ||
                        questions.Exists(q => time + duration >= q.Time - IntergalacticMathLead && time <= q.Time + .5f))
                        continue;

                    int lane = IntergalacticLane(tick);
                    AddRhythmNote(time, lane, duration);
                    if ((accent == 'A' && tier >= 4) || (accent == 'B' && tier == 5))
                    {
                        int partner = (lane + 2) % 4;
                        while (partner == lane || partner == IntergalacticLane(tick - 1) || partner == IntergalacticLane(tick + 1))
                            partner = (partner + 1) % 4;
                        AddRhythmNote(time, partner);
                    }
                }
            }
        }

        static int IntergalacticLane(int tick) => (tick + tick / 4 + 4) % 4;
    }
}
