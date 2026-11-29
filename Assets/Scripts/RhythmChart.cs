using System;

namespace RhythmMilestone
{
    public sealed partial class RhythmGamePrototype
    {
        // One token per sixteenth note, in groups of one beat. D/F/J/K are key
        // presses, adjacent letters form a chord, lowercase is a drag, and a
        // trailing digit gives the length of a hold in sixteenths. Dots are rests.
        static readonly string[][] Bars = {
            // Easy
            new[] {
                "D . . .  . . . .  J . . .  . . . .",
                "F . . .  . . . .  K . . .  . . J ."
            },
            // Normal
            new[] {
                "D . . .  J . . .  F . . .  K . J .",
                "F4 . . .  . . J .  D . K .  F . . ."
            },
            // Hard
            new[] {
                "D . J .  F . K .  D . J .  F . K .",
                "D4 . J .  K . F .  J . d .  K . F .",
                "F . K .  D J F .  K . D .  J . F .",
                "D . J .  F . K .  j . F .  K . D ."
            },
            // Expert
            new[] {
                "DK . F .  J D K .  F . J .  D K F .",
                "D4 . J K  . J F .  DK . F .  J D K .",
                "F J D .  K . F J  DK . F .  k . D .",
                "FJ . D K  F . J .  D J F K  D . J ."
            },
            // Master
            new[] {
                "DK F J D  K F DJ K  F J D K  FJ D K F",
                "J2 D K F  J D FK J  D K F J  DK F J .",
                "FK D J F  K D FJ K  D J F K  DJ F K D",
                "FJ D K F  J D FK J  D K F J  DK F k ."
            }
        };

        void AddRhythmChart()
        {
            var score = Bars[(int)rhythm];
            var bars = Array.ConvertAll(score, bar => bar.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            float sixteenth = 60f / Bpm / 4;
            for (int bar = 0; ; bar++)
            {
                // Leave a bar for the count-in and mirror each repeat of the phrase.
                int startTick = (bar + 1) * 16;
                if (startTick * sixteenth >= MathLesson.SongDuration - 1.5f) break;
                bool mirror = bar / bars.Length % 2 == 1;
                var slots = bars[bar % bars.Length];
                for (int step = 0; step < slots.Length; step++)
                {
                    float time = (startTick + step) * sixteenth;
                    string token = slots[step];
                    if (token == "." || time >= MathLesson.SongDuration - 1.5f) continue;
                    for (int i = 0; i < token.Length; i++)
                    {
                        char key = token[i];
                        int lane = "DFJK".IndexOf(char.ToUpperInvariant(key));
                        int holdTicks = i + 1 < token.Length && char.IsDigit(token[i+1]) ? token[++i] - '0' : 0;
                        float duration = holdTicks * sixteenth;
                        if (questions.Exists(q => time + duration >= q.Time - MathLesson.EquationLeadTime && time <= q.Time + .5f))
                            continue;
                        AddRhythmNote(time, mirror ? 3-lane : lane, duration, char.IsLower(key) ? NoteGesture.Drag : NoteGesture.Tap);
                    }
                }
            }
        }
    }
}
