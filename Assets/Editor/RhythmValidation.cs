#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using RhythmMilestone;

public static class RhythmValidation
{
    static int checks;
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static void Check(bool condition,string message) { if(!condition) throw new Exception(message); checks++; }
    static object Get(object obj,string field)=>obj.GetType().GetField(field,Flags).GetValue(obj);
    static object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,Flags).Invoke(obj,args);
    static void Set(object obj,string field,object value)=>obj.GetType().GetField(field,Flags).SetValue(obj,value);
    static List<MathQuestion> Questions(object game)=>(List<MathQuestion>)Get(game,"questions");

    public static void Run()
    {
        try
        {
            var hold=new HoldTracker(2); hold.Begin();
            ValidateRhythmClock();
            Check(hold.Tick(1,true)==HoldTracker.Result.Holding,"Sustain pressed");
            Check(hold.Tick(2,true)==HoldTracker.Result.Complete,"Complete at tail");
            Check(hold.Tick(3,false)==HoldTracker.Result.Complete,"No duplicate tail reward");
            hold=new HoldTracker(2); hold.Begin(); Check(hold.Tick(1,false)==HoldTracker.Result.Broken,"Early release breaks");
            Check(hold.Tick(2,true)==HoldTracker.Result.Broken,"Cannot revive broken hold");
            hold=new HoldTracker(2); hold.Begin(); Check(hold.Tick(1.94f,false)==HoldTracker.Result.Complete,"Forgiving final release");
            var bank = Resources.Load<TextAsset>("LinearEquations");
            string generatedBank = File.ReadAllText("Math_Question_Generator/questions.csv").Replace("\r\n", "\n");
            Check(bank != null && generatedBank.StartsWith(bank.text.Replace("\r\n", "\n").TrimEnd('\n') + "\n", System.StringComparison.Ordinal),
                "The generated bank starts with the bundled linear equations");
            int[] answers={5,5};
            for(int level=0;level<2;level++)
            {
                var questions=level==0 ? MathLesson.CreateTutorial() : MathLesson.CreateSongQuestions(128,MathSubject.Algebra,0);
                Check(questions.Count==(level==0?2:10),"Level question count");
                for(int i=0;i<questions.Count;i++)
                {
                    var q=questions[i];
                    Check(q.Choices.Distinct().Count()==4,"Four distinct choices");
                    Check(q.Choices[q.CorrectLane]==q.Answer,"Exactly one correct lane");
                    if(level==0) Check(q.Answer==answers[i],"Known tutorial arithmetic");
                    if(i+1<questions.Count) Check(q.Time+q.Duration+.38f<questions[i+1].Time,"Enough room between questions and holds");
                }
                if (level == 1) ValidateAlgebra(questions, 0);
            }
            var root=new GameObject("Validation"); var game=root.AddComponent<RhythmGamePrototype>(); Call(game,"Awake");
            var audio=(PulseAudio)Get(game,"sound"); Call(audio,"Awake");
            Check(!(bool)Get(game,"playing") && ((GameObject)Get(game,"menu")).activeSelf,"Boots to level select");
            foreach(string name in new[]{"click","correct","drag","wrong","hold","kick","snare","hat"})
            {
                AudioClip clip=(AudioClip)Get(audio,name);
                Check(clip!=null && clip.frequency==44100 && clip.channels==1,"Generated sound format");
                var samples=new float[clip.samples]; clip.GetData(samples,0);
                Check(samples.Any(v=>Math.Abs(v)>.01f),"Sound contains audible signal");
                Check(samples.All(v=>!float.IsNaN(v)&&Math.Abs(v)<=1),"Finite, unclipped samples");
            }
            audio.ToggleMute(); Check(audio.Muted,"Mute enabled"); audio.ToggleMute(); Check(!audio.Muted,"Mute disabled");
            for(int level=0;level<2;level++)
            {
                game.StartLevel(level); Set(game,"autoplay",true);
                Check((bool)Get(game,"playing") && !((GameObject)Get(game,"menu")).activeSelf,"Starting level switches screens");
                int expected=ExpectedJudgments(game);
                for(float t=-2;t<121;t+=.016f) { Call(game,"Spawn",t); Call(game,"TickNotes",t); }
                Check((int)Get(game,"score")==expected*1000,"Autoplay only scores correct answers and tails");
                Check((int)Get(game,"combo")==expected && (int)Get(game,"judgments")==expected,"Distractors do not break combo");
                Check((int)Get(game,"mistakes")==0 && ((IList)Get(game,"notes")).Count==0,"Every question resolves once");
                Call(game,"Complete"); Check(!(bool)Get(audio,"running"),"Beat stops at results");
                Check(((UnityEngine.UI.Text)Get(game,"resultText")).text.Contains($"{Questions(game).Count} / {Questions(game).Count} math answers correct"),"Only equations count toward math results");
                Check(((GameObject)Get(game,"resultButtons")).activeSelf,"Results navigation visible");
                Call(game,"OpenAnswerReview");
                Check(((UnityEngine.UI.Text)Get(game,"reviewChoice")).text.StartsWith("Autoplay"),"Automated answers are labeled in review");
            }
            game.StartLevel(0); var lesson=Questions(game);
            ResolveEarlierNotes(game,lesson[0].Time);
            Call(game,"Spawn",lesson[0].Time); Call(game,"TryHit",lesson[0].CorrectLane,lesson[0].Time);
            Check((int)Get(game,"score")==1000 && (int)Get(game,"combo")==1,"Manual correct math choice");
            Call(game,"TickNotes",lesson[0].Time+.4f);
            Check((int)Get(game,"score")==1000 && (int)Get(game,"mistakes")==0,"Ignoring wrong options is safe");
            Call(game,"Spawn",lesson[1].Time); Call(game,"TryHit",(lesson[1].CorrectLane+1)%4,lesson[1].Time);
            Check((int)Get(game,"score")==500 && (int)Get(game,"combo")==0,"Wrong answer loses 500 and breaks combo");
            Call(game,"TickNotes",lesson[1].Time+.5f);
            Check((int)Get(game,"judgments")==2 && (int)Get(game,"mistakes")==1,"Wrong round cannot also trigger a miss");
            Check((int)Get(game,"correctAnswers")==1 && ((UnityEngine.UI.Text)Get(game,"feedbackText")).text.Contains("Answer 5"),"Wrong answer reveals the solution and earns no math credit");
            Call(game,"Complete");
            Call(game,"OpenAnswerReview");
            Check((int)Get(game,"reviewIndex")==1 && lesson[1].SelectedLane==(lesson[1].CorrectLane+1)%4,"Review opens at the first mistake and remembers the selected lane");
            Check(((UnityEngine.UI.Text)Get(game,"reviewSolution")).text==lesson[1].Solution,"Review displays the matching worked solution");
            ((UnityEngine.UI.Button)Get(game,"previousAnswer")).onClick.Invoke();
            Check((int)Get(game,"reviewIndex")==0 && !((UnityEngine.UI.Button)Get(game,"previousAnswer")).interactable,"Review navigates back to the first question");
            Call(game,"CloseAnswerReview");
            Check(((GameObject)Get(game,"resultSummary")).activeSelf,"Review returns to results");
            Call(game,"Restart");
            Check(lesson.All(q=>!q.SelectedLane.HasValue && !q.AutoAnswered),"Retry clears the previous answers");
            Check((int)Get(game,"correctAnswers")==0,"Retry clears math score");
            Check((int)Get(game,"score")==0 && (int)Get(game,"next")==0 && Questions(game).All(q=>!q.Resolved),"Retry resets round state");
            Call(game,"Spawn",lesson[0].Time); Call(game,"TryHit",lesson[0].CorrectLane,lesson[0].Time+.2f);
            Check((int)Get(game,"score")==650,"Tutorial has forgiving GOOD timing");
            Call(game,"Restart");
            float holdStart=5f;
            ResolveEarlierNotes(game,holdStart);
            Call(game,"Spawn",holdStart); Call(game,"TryHit",2,holdStart);
            Check((int)Get(game,"score")==1000,"Tutorial hold starts");
            var held=((bool[])Get(game,"heldLanes"));
            held[2]=true;
            Call(game,"TickNotes",holdStart+.10f);
            var sustain=((IList)Get(game,"notes")).Cast<object>().Single(n=>(bool)Get(n,"started"));
            var cap=(SpriteRenderer)Get(sustain,"cap");
            var markers=(SpriteRenderer[])Get(sustain,"markers");
            float capY=cap.transform.localPosition.y;
            Check(markers.Count(m=>m.enabled)==3,"Early hold shows three remaining duration markers");
            Call(game,"TickNotes",holdStart+.7f);
            Check(cap.transform.localPosition.y<capY && markers.Count(m=>m.enabled)==1,"Release cap and duration markers count down together");
            held[2]=false;
            Call(game,"TickNotes",holdStart+.75f);
            Check((int)Get(game,"score")==750 && (int)Get(game,"combo")==0 && (int)Get(game,"brokenHolds")==1,"Early release loses points and combo");
            Call(game,"Restart");
            for(float t=-2;t<21;t+=.016f) { Call(game,"Spawn",t); Call(game,"TickNotes",t); }
            Check((int)Get(game,"judgments")==6 && (int)Get(game,"mistakes")==5 && (int)Get(game,"score")==0,"Only playable notes count as misses, score floors at zero");
            Call(game,"Complete"); Call(game,"OpenAnswerReview");
            Check(((UnityEngine.UI.Text)Get(game,"reviewChoice")).text.StartsWith("Missed"),"Unanswered prompts are distinguished from wrong choices");
            Call(game,"ShowMenu");
            Check(!(bool)Get(game,"playing") && !(bool)Get(audio,"running") && ((IList)Get(game,"notes")).Count==0,"Menu stops audio and clears playfield");
            ValidateVisual(game);
            ValidateSetup(game);
            ValidateIntergalactic(game,audio);
            ValidateSync(game,audio);
            ExportBeat(audio);
            ExportHitPreview(audio);
            Debug.Log("VISUAL RHYTHM VALIDATION PASSED: "+checks+" checks.");
            EditorApplication.Exit(0);
        }
        catch(Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }

    static void ValidateRhythmClock()
    {
        var type=typeof(RhythmGamePrototype).Assembly.GetType("RhythmMilestone.RhythmClock",true);
        var clock=Activator.CreateInstance(type,true);
        var reset=type.GetMethod("Reset",Flags,null,new[] { typeof(double),typeof(double),typeof(double) },null);
        var sample=type.GetMethod("Sample",Flags,null,new[] { typeof(double),typeof(double) },null);
        var time=type.GetProperty("Time",Flags);
        const double block=1024d/48000;
        reset.Invoke(clock,new object[] { 0d,0d,block });
        double previous=0, largestStep=0, smallestStep=1, furthestFromAudio=0;
        for(int n=1;n<=120*211;n++)
        {
            double wall=n/120d;
            double dsp=Math.Floor(wall/block)*block;
            sample.Invoke(clock,new object[] { dsp,wall });
            double now=(double)time.GetValue(clock);
            if(n>120)
            {
                largestStep=Math.Max(largestStep,now-previous);
                smallestStep=Math.Min(smallestStep,now-previous);
                furthestFromAudio=Math.Max(furthestFromAudio,Math.Abs(wall-now));
            }
            previous=now;
        }
        Check(smallestStep>.005 && largestStep<.012,"Notes move every frame between audio mixer blocks");
        Check(furthestFromAudio<block,"The smoothed chart clock stays locked during a full-length song");
        double stoppedDsp=Math.Floor(211d/block)*block;
        for(int i=1;i<=120;i++)
            sample.Invoke(clock,new object[] { stoppedDsp,211d+i/120d });
        Check((double)time.GetValue(clock)<=stoppedDsp+block,"A paused mixer stops the chart clock");
    }

    static int ExpectedJudgments(RhythmGamePrototype game)
    {
        return ((IList)Get(game,"chart")).Cast<object>()
            .Where(n=>(int)Get(n,"lane")==((MathQuestion)Get(n,"question")).CorrectLane)
            .Sum(n=>(float)Get(n,"duration")>0?2:1);
    }

    static void ResolveEarlierNotes(RhythmGamePrototype game,float time)
    {
        foreach(var note in (IList)Get(game,"chart"))
            if((float)Get(note,"time")<time) ((MathQuestion)Get(note,"question")).Resolved=true;
    }

    static void ValidateAlgebra(List<MathQuestion> questions, int comfort)
    {
        Check(questions.Select(q => q.Prompt).Distinct().Count() == questions.Count, "No repeated equation in a song");
        for (int i = 0; i < questions.Count; i++)
        {
            MathQuestion q = questions[i];
            var match = System.Text.RegularExpressions.Regex.Match(q.Prompt, @"^(\d*)x(?: ([+−]) (\d+))? = (-?\d+)$");
            Check(match.Success, "Readable linear equation");
            int a = match.Groups[1].Length == 0 ? 1 : int.Parse(match.Groups[1].Value);
            int b = match.Groups[3].Length == 0 ? 0 : int.Parse(match.Groups[3].Value);
            if (match.Groups[2].Value == "−") b = -b;
            Check(a * q.Answer + b == int.Parse(match.Groups[4].Value), "Displayed equation has the advertised solution");
            Check(q.Solution.EndsWith($"x = {q.Answer}."),"Algebra working ends with the solution");
            Check(comfort == 0 ? a <= 5 : comfort == 1 ? a >= 6 && a <= 12 : a >= 13, "Algebra matches math comfort");
            Check(q.Choices.Distinct().Count() == 4 && q.Choices[q.CorrectLane] == q.Answer, "One correct answer per equation");
        }
    }

    static void ValidateVisual(RhythmGamePrototype game)
    {
        game.StartLevel(2);
        var math=Questions(game);
        var originalChart = math.ToArray();
        Check(math.Count==10,"Orbit has ten spaced math questions");
        ValidateAlgebra(math, 0);
        for(int i=1;i<math.Count;i++)
            Check(math[i].Time-math[i-1].Time>11f,"Orbit gives about twelve seconds between questions");
        var chart=(IList)Get(game,"chart"); int expected=0;
        var bonuses=new List<object>();
        foreach(var n in chart)
        {
            if((bool)Get(n,"bonus")) bonuses.Add(n);
            if((int)Get(n,"lane")==((MathQuestion)Get(n,"question")).CorrectLane)
                expected+=(float)Get(n,"duration")>0?2:1;
        }
        Check((float)Get(game,"chartEnd")==120f && bonuses.Count>60,"Orbit fills two minutes with rhythm notes between questions");
        Check(!((UnityEngine.UI.Text)Get(game,"lessonText")).gameObject.activeSelf,"Main levels hide tutorial instructions");
        Call(game,"UpdateQuestion",0f);
        Check(!((GameObject)Get(game,"questionCard")).activeSelf,"Question stays hidden during rhythm play");
        Call(game,"UpdateQuestion",math[0].Time-6f);
        Check(((GameObject)Get(game,"questionCard")).activeSelf,"Equation appears six seconds before the answer beat");
        Check(bonuses.All(n => math.All(q => (float)Get(n,"time") + (float)Get(n,"duration") < q.Time - 6f || (float)Get(n,"time") > q.Time + .5f)), "Equation-solving windows are free of rhythm inputs");
        for(int i=0;i<chart.Count;i++) for(int j=i+1;j<chart.Count;j++)
        {
            var a=chart[i]; var b=chart[j];
            if((int)Get(a,"lane")!=(int)Get(b,"lane")) continue;
            Check((float)Get(b,"time")>=(float)Get(a,"time")+(float)Get(a,"duration")+.18f,"No overlapping input windows on a lane");
        }
        Set(game,"autoplay",true);
        for(float t=-2;t<121;t+=.016f) { Call(game,"UpdateVisuals",t); Call(game,"Spawn",t); Call(game,"TickNotes",t); }
        Check((int)Get(game,"score")==expected*1000 && (int)Get(game,"combo")==expected && (int)Get(game,"mistakes")==0,"Full Orbit autoplay including holds and drag");
        Check(((IList)Get(game,"notes")).Count==0,"Orbit resolves every visual note");
        Call(game,"Restart");
        Check(Questions(game).SequenceEqual(originalChart) && math.All(q => !q.Resolved), "Retry replays the same algebra chart");
        var tracks=(Transform[])Get(game,"tracks");
        for(int phase=0;phase<6;phase++)
        {
            float beat=phase*16+8,t=beat*120/96;
            var pose=VisualMotion.Sample(beat);
            Check(pose.Phase==phase,"All six visual phases are reachable");
            Call(game,"UpdateVisuals",t);
            for(int lane=0;lane<4;lane++)
            {
                Vector2 position=VisualMotion.LanePosition(pose,lane);
                Check(Vector2.Distance(position,tracks[lane].position)<.001f,"Runtime lane matches motion model");
                Check((int)Call(game,"PickLane",tracks[lane].position,t)==lane,"Mouse picking follows rotating and split lanes");
                Check(Mathf.Abs(position.x)<4 && Mathf.Abs(position.y)<4,"Receptors stay inside playable area");
            }
            var calm=VisualMotion.Sample(beat,true);
            Check(calm.PrimaryAngle==0 && calm.SecondaryAngle==0,"Reduced motion keeps all lanes horizontal");
        }
        for(int boundary=16;boundary<=80;boundary+=16)
        {
            var before=VisualMotion.Sample(boundary-.001f); var after=VisualMotion.Sample(boundary+.001f);
            for(int lane=0;lane<4;lane++)
                Check(Vector2.Distance(VisualMotion.LanePosition(before,lane),VisualMotion.LanePosition(after,lane))<.01f,"Phase transitions have no position jump");
        }
        foreach(NoteGesture gesture in new[]{NoteGesture.Drag})
        {
            Call(game,"Restart"); Set(game,"autoplay",false);
            object target=bonuses.First(n=>((MathQuestion)Get(n,"question")).Gesture==gesture);
            var q=(MathQuestion)Get(target,"question");
            foreach(var n in chart) ((MathQuestion)Get(n,"question")).Resolved=true;
            q.Resolved=false;
            Call(game,"Spawn",q.Time);
            Call(game,"TryHit",q.CorrectLane,q.Time);
            Check((int)Get(game,"score")==0 && (int)Get(game,"mistakes")==0,"Preparing a gesture is not punished");
            if(gesture==NoteGesture.Drag)
            {
                Call(game,"TryGesture",q.CorrectLane,q.Time-.15f,gesture);
                Check((int)Get(game,"score")==0 && !q.Resolved,"An early held drag waits for the judgment line");
            }
            Call(game,"TryGesture",q.CorrectLane,q.Time,gesture);
            Check((int)Get(game,"score")==1000 && q.Resolved,"Manual gesture completes its own note type");
            Call(game,"TryGesture",q.CorrectLane,q.Time,gesture);
            Check((int)Get(game,"score")==1000,"Gesture scan cannot award duplicate points");
        }
        Call(game,"Restart");
        Check(((IList)Get(game,"notes")).Count==0 && bonuses.All(n=>!((MathQuestion)Get(n,"question")).Resolved),"Retry restores bonus state too");
        Call(game,"ShowMenu");
        Check(((GameObject)Get(game,"menu")).GetComponentsInChildren<UnityEngine.UI.Button>().Count(button=>button.name=="Level Card")==4,"Four level cards");
    }

    static void ValidateIntergalactic(RhythmGamePrototype game,PulseAudio audio)
    {
        var menu=(GameObject)Get(game,"menu");
        var card=menu.GetComponentsInChildren<UnityEngine.UI.Button>().Single(button =>
            button.GetComponentsInChildren<UnityEngine.UI.Text>().Any(text => text.text=="Intergalactic Bound"));
        var clip=(AudioClip)Get(game,"intergalacticAudio");
        Check(card.interactable==(clip!=null),"Song card is enabled when its local audio is available");
        if(clip==null) return;

        bool fullSong=Get(game,"intergalacticFullBars")!=null;
        var offsetProperty=game.GetType().GetProperty("IntergalacticOffset",Flags);
        float offset=(float)offsetProperty.GetValue(game);
        Check(fullSong ? clip.length>210 && clip.length<213 : clip.length>30 && clip.length<32,"Intergalactic Bound audio has the expected duration");
        int mathCount=fullSong?9:1;
        var setup=(GameObject)Get(game,"setupPanel");
        var music=(AudioSource)Get(audio,"music");
        int previous=0;
        foreach(RhythmDifficulty difficulty in Enum.GetValues(typeof(RhythmDifficulty)))
        {
            card.onClick.Invoke();
            Check(setup.activeInHierarchy,"Intergalactic Bound opens song setup");
            void Press(string name) => setup.GetComponentsInChildren<UnityEngine.UI.Button>().Single(button => button.name==name).onClick.Invoke();
            Press(difficulty.ToString());
            Press(difficulty==RhythmDifficulty.Master?"Orbital":"Standard");
            Press("Play");
            Check(music.clip==clip && Mathf.Abs((float)Get(game,"chartEnd")-clip.length)<.001f,"The song clip sets playback and chart length");
            var notes=((IList)Get(game,"chart")).Cast<object>().Where(note=>(bool)Get(note,"bonus"))
                .Select(note=>(MathQuestion)Get(note,"question")).ToArray();
            Check(notes.Length>previous,"Every difficulty adds notes");
            previous=notes.Length;
            const float step=60f/140f/4;
            float drop=offset+(fullSong?16:9)*16*step;
            Check(notes.Any(note=>Mathf.Abs(note.Time-drop)<.001f),"Every difficulty maps the chorus drop");
            Check(notes.All(note=>Mathf.Abs((note.Time-offset)/step-Mathf.Round((note.Time-offset)/step))<.001f),"Notes stay on the sixteenth grid");
            if(fullSong) Check(notes.Any(note=>note.Time>200),"The full chart covers the outro");
            Check(notes.GroupBy(note=>note.Time).Any(group=>group.Count()==2)==(difficulty>=RhythmDifficulty.Expert),"Chords start on Expert");
            foreach(var lane in notes.GroupBy(note=>note.CorrectLane))
            {
                float tail=-1;
                foreach(var note in lane)
                {
                    Check(note.Time-tail>=.18f,"There is room to release and press each lane again");
                    tail=note.Time+note.Duration;
                }
            }
            Set(game,"autoplay",true);
            for(float t=-1.5f;t<clip.length;t+=.016f) { Call(game,"Spawn",t); Call(game,"TickNotes",t); }
            Check((int)Get(game,"score")==ExpectedJudgments(game)*1000 && (int)Get(game,"correctAnswers")==mathCount,"The whole song and its math prompts can be cleared");
            Debug.Log($"INTERGALACTIC CHART {difficulty}: {notes.Length} rhythm heads");
            Call(game,"ShowMenu");
        }
    }

    static void ValidateSetup(RhythmGamePrototype game)
    {
        var menu=(GameObject)Get(game,"menu");
        var setup=(GameObject)Get(game,"setupPanel");
        void Press(string name) => setup.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b => b.name==name).onClick.Invoke();
        var slider=(UnityEngine.UI.Slider)Get(game,"comfortSlider");
        menu.GetComponentsInChildren<UnityEngine.UI.Button>()[2].onClick.Invoke();
        Check(setup.activeInHierarchy && !(bool)Get(game,"playing"),"Orbit opens setup before playing");
        Press("Back");
        Check(!setup.activeSelf && menu.activeSelf,"Back returns to song selection");
        menu.GetComponentsInChildren<UnityEngine.UI.Button>()[1].onClick.Invoke();
        Press("Easy"); Press("Orbital"); Press("Geometry"); slider.value=2;
        Press("Algebra"); Check(slider.value==0,"Comfort is independent for each subject");
        Press("Geometry"); Check(slider.value==2,"Returning to geometry restores its slider");
        Press("Play");
        Check((bool)Get(game,"playing") && !setup.activeSelf && !(bool)Get(game,"advanced"),"Setup starts the selected Basic song");
        Check((bool)Get(game,"orbital"),"Easy chart can start in Orbital mode");
        ValidateCharts(game);
        for(int comfort=0;comfort<=2;comfort++)
        {
            ValidateAlgebra(MathLesson.CreateSongQuestions(144,MathSubject.Algebra,comfort),comfort);
            var questions=MathLesson.CreateSongQuestions(128,MathSubject.Geometry,comfort);
            Check(questions.Count==10 && questions.Select(q=>q.Instruction+q.Prompt).Distinct().Count()==10,"Ten distinct geometry questions per chart");
            foreach(var q in questions)
            {
                var numbers=System.Text.RegularExpressions.Regex.Matches(q.Prompt,@"\d+").Cast<System.Text.RegularExpressions.Match>().Select(m=>int.Parse(m.Value)).ToArray();
                int a=numbers[0], b=numbers.Last(), expected;
                switch(q.Instruction)
                {
                    case "Square perimeter": expected=4*a; break;
                    case "Rectangle perimeter": expected=2*(a+b); break;
                    case "Triangle area": expected=a*b/2; break;
                    case "Missing triangle angle": expected=180-a-b; break;
                    case "Right triangle · find the hypotenuse": expected=(int)Math.Sqrt(a*a+b*b); break;
                    case "Triangle · find the height": expected=2*a/b; break;
                    default: throw new Exception("Unknown geometry prompt");
                }
                Check(q.Answer==expected && q.Choices.Distinct().Count()==4 && q.Choices[q.CorrectLane]==expected,"Geometry prompt and answer choices agree");
                Check(q.Solution.Contains(expected.ToString()),"Geometry working includes the calculated answer");
            }
        }
        Call(game,"ShowMenu");
        menu.GetComponentsInChildren<UnityEngine.UI.Button>()[2].onClick.Invoke();
        Press("Master"); Press("Standard"); Press("+");
        Check((int)Get(game,"speedStep")==5,"Setup speed advances by a quarter");
        Press("Play");
        Check(!(bool)Get(game,"orbital"),"Master chart can start in Standard mode");
        ValidateLaneGuides(game);
        ReplayMaster(game);
        Call(game,"ShowMenu");
    }

    static void ValidateCharts(RhythmGamePrototype game)
    {
        foreach (bool fastSong in new[]{false,true})
        {
            Set(game,"advanced",fastSong);
            int previousCount=0;
            foreach (RhythmDifficulty difficulty in Enum.GetValues(typeof(RhythmDifficulty)))
            {
                Set(game,"rhythm",difficulty);
                MathQuestion[] previous=null;
                foreach(bool orbital in new[]{false,true})
                {
                    Set(game,"orbital",orbital);
                    Call(game,"BuildChart");
                    var notes=((IList)Get(game,"chart")).Cast<object>().Where(n=>(bool)Get(n,"bonus")).Select(n=>(MathQuestion)Get(n,"question")).ToArray();
                    Call(game,"UpdateVisuals",27f);
                    var lane=((Transform[])Get(game,"tracks"))[0];
                    float angle=Mathf.Abs(Mathf.DeltaAngle(0,lane.eulerAngles.z));
                    Check(orbital ? angle>.1f : angle<.01f,"Only Orbital rotates the chart");
                    if(previous!=null)
                    {
                        Check(previous.Select(n=>(n.Time,n.CorrectLane,n.Duration,n.Gesture)).SequenceEqual(notes.Select(n=>(n.Time,n.CorrectLane,n.Duration,n.Gesture))),"Lane mode preserves every note");
                        break;
                    }
                    previous=notes;
                    Check(notes.Length>previousCount,"Difficulty increases note count");
                    previousCount=notes.Length;
                    Check(notes.Any(n=>n.Gesture==NoteGesture.Hold)==(difficulty!=RhythmDifficulty.Easy),"Hold progression");
                    Check(notes.Any(n=>n.Gesture==NoteGesture.Drag)==(difficulty>=RhythmDifficulty.Hard),"Drag progression");
                    var groups=notes.GroupBy(n=>n.Time).ToArray();
                    Check(groups.Any(g=>g.Count()>1)==(difficulty>=RhythmDifficulty.Expert),"Chord progression");
                    var ends=new float[]{-10,-10,-10,-10};
                    foreach(var group in groups)
                    {
                        Check(group.Count()+ends.Count(end=>end>group.Key+.001f)<=2,"At most two keys needed together");
                        foreach(var n in group)
                        {
                            Check(n.Time-ends[n.CorrectLane]>=.18f,"Lane can be released and pressed again");
                            ends[n.CorrectLane]=n.Time+n.Duration;
                        }
                    }
                    Check(notes.All(n=>Questions(game).All(q=>n.Time+n.Duration<q.Time-MathLesson.EquationLeadTime || n.Time>q.Time+.5f)),"Solve windows stay clear on every tier");
                    Check(Questions(game).All(q=>q.Instruction.Contains("find the")),"Math comfort survives chart changes");
                    int peak=notes.Max(n=>notes.Count(m=>m.Time>=n.Time && m.Time<n.Time+1f));
                    if(difficulty==RhythmDifficulty.Master) Check(notes.Length>=430 && peak>=10,"Master sustains dense streams");
                    Debug.Log($"CHART METRICS {(fastSong ? 144 : 128)} BPM {difficulty}: {notes.Length} rhythm heads, {peak} heads in busiest second");
                }
            }
        }
    }

    static void ValidateLaneGuides(RhythmGamePrototype game)
    {
        var chart=((IList)Get(game,"chart")).Cast<object>().ToArray();
        foreach(var row in chart.GroupBy(n=>(float)Get(n,"time")))
        {
            bool chord=row.Count()==2 && row.All(n=>(bool)Get(n,"bonus"));
            Check(row.All(n=>(Get(n,"chordPartner")!=null)==chord),"Only simultaneous playable heads get chord marks");
        }
        var target=chart.First(n=>Get(n,"chordPartner")!=null && (float)Get(n,"time")>46f && (float)Get(n,"time")<56f);
        float hit=(float)Get(target,"time"), t=hit-.18f;
        var tracks=(Transform[])Get(game,"tracks");
        var rows=(SpriteRenderer[,])Get(game,"beatGuides");
        foreach(bool orbital in new[]{false,true})
        {
            Set(game,"orbital",orbital);
            foreach(int speed in new[]{2,12})
            {
                Set(game,"speedStep",speed);
                Call(game,"Restart"); ResolveEarlierNotes(game,t);
                Call(game,"UpdateVisuals",t); Call(game,"Spawn",t); Call(game,"TickNotes",t);
                var pair=((IList)Get(game,"notes")).Cast<object>().Where(n=>(float)Get(Get(n,"data"),"time")==hit).ToArray();
                var link=pair.Select(n=>(SpriteRenderer)Get(n,"chordLink")).Single(s=>s!=null);
                var heads=pair.Select(n=>((GameObject)Get(n,"obj")).transform).OrderBy(h=>Array.IndexOf(tracks,h.parent)).ToArray();
                Check(heads.Length==2 && heads.All(h=>h.Find("Chord mark")!=null),"Both chord heads have matching marks");
                Check(Vector3.Distance(link.transform.TransformPoint(Vector3.left*.5f),heads[0].position)<.001f &&
                      Vector3.Distance(link.transform.TransformPoint(Vector3.right*.5f),heads[1].position)<.001f,"Link spans both actual note heads");
                float travel=(orbital?2.7f:3.8f)*speed*.25f;
                Check(Mathf.Abs(heads[0].localPosition.y-(hit-t)*travel)<.001f,"Scroll setting controls distance to receptor");
                float beatSeconds=60f/144f;
                float beatY=(Mathf.Ceil(t/beatSeconds)*beatSeconds-t)*travel;
                float actualY=tracks[0].InverseTransformPoint(rows[0,0].transform.position).y;
                Check(rows[0,0].enabled && Mathf.Abs(actualY-beatY)<.001f,"First guide line follows the song clock at every speed");
            }
        }
        Set(game,"orbital",false);
        Call(game,"Restart");
    }

    static void ReplayMaster(RhythmGamePrototype game)
    {
        var inputs=((IList)Get(game,"chart")).Cast<object>()
            .Where(n=>(int)Get(n,"lane")==((MathQuestion)Get(n,"question")).CorrectLane)
            .Select(n=>(MathQuestion)Get(n,"question")).ToArray();
        int next=0;
        var held=(bool[])Get(game,"heldLanes");
        float[] releases={-1,-1,-1,-1};
        for(int frame=0;frame<=121*30;frame++)
        {
            float t=frame/30f;
            if (frame==30*37) for(int i=0;i<10;i++) ((UnityEngine.UI.Button)Get(game,"hudSlower")).onClick.Invoke();
            if (frame==30*83) for(int i=0;i<10;i++) ((UnityEngine.UI.Button)Get(game,"hudFaster")).onClick.Invoke();
            Call(game,"Spawn",t);
            for(int lane=0;lane<4;lane++) held[lane]=releases[lane]>=t;
            while(next<inputs.Length && inputs[next].Time<=t)
            {
                var n=inputs[next++];
                Call(game,"TryHit",n.CorrectLane,t);
                held[n.CorrectLane]=true;
                releases[n.CorrectLane]=n.Time+n.Duration;
            }
            for(int lane=0;lane<4;lane++) if(held[lane]) Call(game,"TryGesture",lane,t,NoteGesture.Drag);
            Call(game,"TickNotes",t);
        }
        int expected=ExpectedJudgments(game);
        Check((int)Get(game,"score")==1000*expected && (int)Get(game,"combo")==expected && (int)Get(game,"mistakes")==0,"30 FPS four-key replay clears Master through manual judgments");
    }

    static void ValidateSync(RhythmGamePrototype game,PulseAudio audio)
    {
        Check(BeatTrack.SampleIndex(1)==44100 && BeatTrack.SampleIndex(.5)==22050,"Audio sample positions are exact");
        var impulse=new float[1000]; BeatTrack.Mix(impulse,new[]{1f,.5f},.01,.25f);
        Check(impulse[441]==.25f && impulse[442]==.125f && impulse[440]==0,"Sound starts at its scheduled sample, without frame rounding");
        Check(BeatTrack.CalibrationOffsetMs(new double[]{.079,.081,.082,.083,.080,.079,.081,.220})==80,"Tap median rejects an outlier");
        Check(BeatTrack.CalibrationOffsetMs(new double[]{-.041,-.039,-.042,-.04})==-40,"Calibration supports earlier visuals");
        Check(BeatTrack.CalibrationOffsetMs(new double[]{.9})==250,"Calibration stays within safe adjustment range");
        for(int level=0;level<3;level++)
        {
            game.StartLevel(level);
            var chart=(IList)Get(game,"chart"); var cues=(float[])Get(audio,"cueTimes"); var expected=new HashSet<float>();
            foreach(var note in chart)
            {
                var q=(MathQuestion)Get(note,"question"); if((int)Get(note,"lane")!=q.CorrectLane) continue;
                Check(cues.Contains(q.Time),"Every answer or bonus has a sample-aligned audio cue"); expected.Add(q.Time);
                if((float)Get(note,"duration")>0)
                { Check(cues.Contains(q.Time+q.Duration),"Hold release has an audio cue"); expected.Add(q.Time+q.Duration); }
            }
            Check(cues.Length==expected.Count,"Simultaneous chord heads and answer options share one cue");
            var backing=(AudioClip)Get(audio,"backing");
            Check(backing!=null && backing.length>(float)Get(game,"chartEnd"),"One backing clip covers the full chart");
            var samples=BeatTrack.Read(backing);
            Check(samples.Any(v=>Math.Abs(v)>.01f) && samples.All(v=>!float.IsNaN(v)&&Math.Abs(v)<=.94f+.00001f),"Rendered track has signal and cannot clip");
            Check(Math.Abs((double)Get(audio,"origin")-(double)Get(game,"songStartDSP"))<.000001,"Music and notes share exactly one DSP origin");
        }
        Set(game,"songStartDSP",AudioSettings.dspTime-5); Set(game,"audioOffsetMs",125);
        float time=(float)game.GetType().GetProperty("SongTime",Flags).GetValue(game);
        Check(Math.Abs(time-4.875f)<.02,"Positive device offset delays visuals and input judgment together");
        Set(game,"audioOffsetMs",0); Call(game,"ShowMenu");
    }

    static void ExportBeat(PulseAudio audio)
    {
        const int rate=44100; float beat=60f/96;
        var output=new float[(int)(beat*16*rate)];
        for(int tick=0;tick<32;tick++)
        {
            Mix((AudioClip)Get(audio,"hat"),output,(int)(tick*beat*.5f*rate),.18f);
            if(tick%4==0) Mix((AudioClip)Get(audio,"kick"),output,(int)(tick*beat*.5f*rate),.6f);
            if(tick%4==2) Mix((AudioClip)Get(audio,"snare"),output,(int)(tick*beat*.5f*rate),.32f);
        }
        Check(output.Max(v=>Math.Abs(v))<1,"Mixed beat does not clip");
        Directory.CreateDirectory("Screenshots");
        WriteWave("Screenshots/tutorial-beat.wav",output);
    }

    static void ExportHitPreview(PulseAudio audio)
    {
        const float beat = 60f / 144;
        float[] targets = { 0, beat, 2*beat, 3*beat, 4*beat, 4.5f*beat, 5*beat, 6*beat, 7*beat };
        audio.Prepare(144, 8*beat, true, targets);
        var backing = BeatTrack.Read((AudioClip)Get(audio,"backing"));
        int lead = BeatTrack.SampleIndex(4*beat);
        var output = new float[lead + backing.Length];
        Array.Copy(backing, 0, output, lead, backing.Length);
        var tap = (AudioClip)Get(audio,"correct");
        var drag = (AudioClip)Get(audio,"drag");
        var release = (AudioClip)Get(audio,"hold");
        Mix(tap,output,0,1);
        Mix(drag,output,BeatTrack.SampleIndex(beat),1);
        Mix(release,output,BeatTrack.SampleIndex(2*beat),1);
        AudioClip[] pattern = { tap, tap, drag, release, tap, tap, drag, tap, release };
        for (int i=0; i<targets.Length; i++)
            Mix(pattern[i],output,lead + BeatTrack.SampleIndex(targets[i]),1);
        Check(output.All(v => Math.Abs(v)<1),"Hit cues and backing play together with headroom");
        WriteWave("Screenshots/hit-sound-preview.wav", output);
    }

    static void WriteWave(string path, float[] output)
    {
        const int rate = BeatTrack.SampleRate;
        using(var writer=new BinaryWriter(File.Create(path)))
        {
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36+output.Length*2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
            writer.Write(rate); writer.Write(rate*2); writer.Write((short)2); writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(output.Length*2);
            foreach(float v in output) writer.Write((short)(v*32767));
        }
    }
    static void Mix(AudioClip clip,float[] output,int offset,float gain)
    { var samples=new float[clip.samples]; clip.GetData(samples,0); for(int i=0;i<samples.Length && i+offset<output.Length;i++) output[i+offset]+=samples[i]*gain; }
}
#endif
