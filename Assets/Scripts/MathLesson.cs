using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace RhythmMilestone
{
    public enum MathSubject { Algebra, Geometry }

    public sealed class MathQuestion
    {
        public readonly string Prompt, Instruction, Solution;
        public readonly int Answer, CorrectLane;
        public readonly int[] Choices;
        public readonly float Time, Duration;
        public readonly NoteGesture Gesture;
        public bool Resolved;
        public int? SelectedLane { get; private set; }
        public bool AutoAnswered { get; private set; }

        public void Resolve(int? lane = null, bool automatic = false)
        {
            Resolved = true;
            SelectedLane = lane;
            AutoAnswered = automatic;
        }

        public void ResetAttempt()
        {
            Resolved = false;
            SelectedLane = null;
            AutoAnswered = false;
        }

        public MathQuestion(string prompt,int answer,int lane,float time,float duration=0,NoteGesture gesture=NoteGesture.Tap,string instruction="",string solution="")
        {
            Prompt=prompt; Instruction=instruction; Solution=solution; Answer=answer; CorrectLane=lane; Time=time; Duration=duration;
            Gesture=duration>0?NoteGesture.Hold:gesture;
            Choices=new int[4];
            for(int i=0;i<4;i++) Choices[i]=i==lane?answer:answer+i-lane;
        }
    }

    public static class MathLesson
    {
        public const float SongDuration = 120f;
        public const int SongQuestionCount = 10;
        public const float EquationLeadTime = 6f;
        static readonly System.Random random = new System.Random();
        static List<Equation> bank;

        public static List<MathQuestion> CreateTutorial() => new List<MathQuestion>
            {
                new MathQuestion("2 + 3 = ?", 5, 1, 12.5f, solution:"Count up three from 2: 3, 4, 5."),
                new MathQuestion("7 − 2 = ?", 5, 3, 17.5f, solution:"Count back two from 7: 6, 5.")
            };

        sealed class Equation
        {
            public string Difficulty, Prompt, Solution, Instruction = "Find x";
            public int Answer;
        }

        static List<Equation> LoadBank()
        {
            var equations = new List<Equation>();
            var asset = Resources.Load<TextAsset>("LinearEquations");
            if (asset == null) throw new InvalidDataException("Missing LinearEquations.csv in Resources.");
            using var reader = new StringReader(asset.text);
            var pattern = new Regex(@"^(\d+)x \+ \((-?\d+)\) = (-?\d+)$");
            reader.ReadLine();
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var fields = line.Split(',');
                if (fields.Length != 5 || fields[1] != "Linear Equation")
                    throw new InvalidDataException($"Invalid question bank row: {line}");
                var match = pattern.Match(fields[3]);
                if (!match.Success || !int.TryParse(fields[4], out int answer))
                    throw new InvalidDataException($"Invalid equation in question {fields[0]}.");
                int coefficient = int.Parse(match.Groups[1].Value);
                int constant = int.Parse(match.Groups[2].Value);
                int target = int.Parse(match.Groups[3].Value);
                if (coefficient <= 0 || (long)coefficient * answer + constant != target)
                    throw new InvalidDataException($"Invalid solution for question {fields[0]}.");
                string variable = coefficient == 1 ? "x" : $"{coefficient}x";
                string term = constant == 0 ? "" : constant > 0 ? $" + {constant}" : $" − {-constant}";
                int product = target - constant;
                string undo = constant == 0 ? "" : constant > 0
                    ? $"Subtract {constant} from both sides. " : $"Add {-constant} to both sides. ";
                string solution = coefficient == 1 ? $"{undo}x = {answer}." :
                    $"{undo}{variable} = {product}. Divide by {coefficient} to get x = {answer}.";
                equations.Add(new Equation { Difficulty = fields[2], Prompt = $"{variable}{term} = {target}", Answer = answer, Solution = solution });
            }
            return equations;
        }

        static T Draw<T>(List<T> pool)
        {
            int index = random.Next(pool.Count);
            T item = pool[index];
            pool.RemoveAt(index);
            return item;
        }

        static List<Equation> GeometryPool(int comfort)
        {
            var pool = new List<Equation>();
            void Add(string instruction, string prompt, int answer, string solution) =>
                pool.Add(new Equation { Instruction = instruction, Prompt = prompt, Answer = answer, Solution = solution });
            for (int n = 2; n <= 12; n++)
            {
                switch (comfort)
                {
                    case 0:
                        Add("Square perimeter", $"Side {n}", 4 * n, $"Four equal sides: 4 × {n} = {4*n}.");
                        Add("Rectangle perimeter", $"Sides {n} and {n + 2}", 4 * n + 4, $"Add both pairs of sides: 2 × ({n} + {n+2}) = {4*n+4}.");
                        break;
                    case 1:
                        Add("Triangle area", $"Base {2*n}, height {n+1}", n * (n + 1), $"Multiply base by height and halve it: {2*n} × {n+1} ÷ 2 = {n*(n+1)}.");
                        Add("Missing triangle angle", $"{3*n}° and {60+n}° given", 120 - 4*n, $"A triangle totals 180°. The last angle is 180° − {3*n}° − {60+n}° = {120-4*n}°.");
                        break;
                    default:
                        Add("Right triangle · find the hypotenuse", $"Legs {3*n} and {4*n}", 5*n, $"Use a² + b² = c². The legs give {3*n}² + {4*n}² = {25*n*n}, so c = {5*n}.");
                        Add("Triangle · find the height", $"Area {n*(n+2)}, base {2*n}", n+2, $"Double the area and divide by the base: 2 × {n*(n+2)} ÷ {2*n} = {n+2}.");
                        break;
                }
            }
            return pool;
        }

        public static List<MathQuestion> CreateSongQuestions(float bpm, MathSubject subject, int comfort)
        {
            var times = new float[SongQuestionCount];
            float secondsPerBeat = 60f / bpm;
            for (int i = 0; i < times.Length; i++)
                times[i] = (float)System.Math.Round((8f + i * 12f) / secondsPerBeat) * secondsPerBeat;
            return CreateQuestions(subject, comfort, times);
        }

        internal static List<MathQuestion> CreateQuestions(MathSubject subject, int comfort, params float[] times)
        {
            List<Equation> pool;
            if (subject == MathSubject.Geometry) pool = GeometryPool(comfort);
            else
            {
                bank ??= LoadBank();
                string difficulty = comfort == 0 ? "Easy" : comfort == 1 ? "Medium" : "Hard";
                pool = bank.FindAll(eq => eq.Difficulty == difficulty);
            }
            var questions = new List<MathQuestion>();
            var lanes = new List<int>(4);
            foreach (float time in times)
            {
                Equation eq = Draw(pool);
                if (lanes.Count == 0) lanes.AddRange(new[] { 0, 1, 2, 3 });
                int lane = Draw(lanes);
                var question = new MathQuestion(eq.Prompt, eq.Answer, lane, time, instruction: eq.Instruction, solution: eq.Solution);
                var offsets = new List<int> { -3, -2, -1, 1, 2, 3 };
                for (int j = 0; j < question.Choices.Length; j++)
                    if (j != lane) question.Choices[j] = eq.Answer + Draw(offsets);
                questions.Add(question);
            }
            return questions;
        }
    }
}
