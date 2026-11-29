using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace RhythmMilestone
{
    public sealed partial class RhythmGamePrototype : MonoBehaviour
    {
        const float LeadIn = 2f, Delay = 1.5f, Perfect = .06f, Good = .12f, Bad = .18f, Miss = .20f;
        const float Speed = 3.8f;
        const int MenuFrameRate = 60, GameplayFrameRate = 120;
        static readonly KeyCode[] Keys = { KeyCode.D, KeyCode.F, KeyCode.J, KeyCode.K };
        readonly Color[] colors = {
            new Color(.22f,.88f,1), new Color(.62f,.47f,1),
            new Color(1,.36f,.67f), new Color(1,.78f,.3f) };
        readonly List<ChartNote> chart = new List<ChartNote>();
        readonly List<Note> notes = new List<Note>();
        readonly List<Effect> effects = new List<Effect>();
        readonly SpriteRenderer[] receptors = new SpriteRenderer[4];
        readonly SpriteRenderer[] beams = new SpriteRenderer[4];
        readonly float[] flashes = new float[4];
        readonly bool[] heldLanes = new bool[4];
        Transform line;
        readonly Transform[] tracks=new Transform[4], lineDecor=new Transform[2];
        readonly TextMesh[] keyLabels=new TextMesh[4];
        readonly SpriteRenderer[] lineCores=new SpriteRenderer[2],lineGlows=new SpriteRenderer[2];
        readonly List<LineRenderer> orbitRings=new List<LineRenderer>();
        GameObject syncPanel;
        Text syncStatus;
        Image syncFlash;
        bool calibrating;
        double calibrationStart;
        readonly List<double> syncTaps=new List<double>();
        int audioOffsetMs,lastTapBeat=int.MinValue;
        const int SyncStepMs=5;
        float syncNoticeUntil;
        string syncNotice;
        bool syncDirty;
        bool advanced, reducedMotion;
        GameObject questionCard;
        MathQuestion displayedQuestion;
        Camera playCamera;
        float Bpm => intergalactic ? IntergalacticBpm : advanced ? 144 : tutorial ? 96 : 128;
        float BeatOffset => intergalactic ? IntergalacticOffset : 0;
        float TravelSpeed => (orbital ? 2.7f : Speed) * SpeedMultiplier;
        Sprite white, capsule, glow;
        Text scoreText, comboText, feedbackText, modeText, resultText;
        Text questionText, lessonText;
        GameObject hud, menu, resultButtons;
        PulseAudio sound;
        List<MathQuestion> questions=new List<MathQuestion>();
        bool playing, tutorial;
        int mouseLane=-1, mistakes, earnedPoints;
        int correctAnswers;
        double songStartDSP;
        readonly RhythmClock rhythmClock=new RhythmClock();
        float HitWindow => tutorial?.35f:Bad;
        float MissLimit => tutorial?.38f:Miss;
        float PerfectLimit => tutorial?.16f:Perfect;
        float GoodLimit => tutorial?.25f:Good;
        Image progress;
        float feedbackAt, comboAt;
        int next, score, combo, maxCombo, judgments, perfectCount, brokenHolds;
        bool autoplay, finished;
        double CurrentAudioTime => Application.isPlaying ? rhythmClock.Time : AudioSettings.dspTime;
        float SongTime => (float)(CurrentAudioTime-songStartDSP)-audioOffsetMs*.001f;
        float chartEnd;
        float EndTime => Mathf.Max(1,chartEnd);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreatePrototype()
        {
            if (FindAnyObjectByType<RhythmGamePrototype>() == null)
                new GameObject("Rhythm Game Prototype").AddComponent<RhythmGamePrototype>();
        }

        void Awake()
        {
            Application.runInBackground=true;
            if (Application.isPlaying)
            {
                // The default desktop quality profile otherwise limits the
                // 120 FPS gameplay target to the display's refresh rate.
                QualitySettings.vSyncCount=0;
                speedStep = Mathf.Clamp(PlayerPrefs.GetInt("PulseNoteSpeedStep",4),MinSpeedStep,MaxSpeedStep);
            }
            white = MakeTexture(0);
            capsule = MakeTexture(1);
            buttonSurface = UnityEngine.Sprite.Create(capsule.texture,capsule.rect,new Vector2(.5f,.5f),
                100,0,SpriteMeshType.FullRect,new Vector4(12,12,12,12));
            recordSleeve = MakeRecordSleeve();
            glow = MakeTexture(2);
            BuildCamera(); BuildBackground(); BuildLine(); BuildUI();
            sound=gameObject.AddComponent<PulseAudio>();
            LoadIntergalactic();
            if(playCamera.GetComponent<AudioListener>()==null) playCamera.gameObject.AddComponent<AudioListener>();
            audioOffsetMs=Application.isPlaying?PlayerPrefs.GetInt("PulseAudioOffsetMs",0):0;
            BuildMenu(); RefreshSpeedControls(); BuildCalibration(); BuildLoadingScreen(); ShowMenu();
        }

        void Update()
        {
            if(calibrating) { UpdateCalibration(); return; }
            if(Input.GetKeyDown(KeyCode.M)) sound.ToggleMute();
            if(Input.GetKeyDown(KeyCode.V)) reducedMotion=!reducedMotion;
            UpdatePresentation();
            if(Input.GetKeyDown(KeyCode.Escape)) { ShowMenu(); return; }
            if(loadingRoutine!=null) return;
            if(Input.GetKeyDown(KeyCode.C)) { OpenCalibration(); return; }
            if(!playing)
            {
                if (setupPanel.activeSelf) return;
                if(Input.GetKeyDown(KeyCode.Alpha1)) RequestLevel(0);
                else if(Input.GetKeyDown(KeyCode.Alpha2)) OpenSetup(1);
                else if(Input.GetKeyDown(KeyCode.Alpha3)) OpenSetup(2);
                else if(intergalacticAudio!=null && Input.GetKeyDown(KeyCode.Alpha4)) OpenSetup(IntergalacticLevel);
                return;
            }
            if (Input.GetKeyDown(KeyCode.R)) { Restart(); return; }
            if (Input.GetKeyDown(KeyCode.A)) autoplay = !autoplay;
            if (!finished)
            {
                if (Input.GetKeyDown(KeyCode.LeftBracket)) TuneDuringPlay(-SyncStepMs);
                if (Input.GetKeyDown(KeyCode.RightBracket)) TuneDuringPlay(SyncStepMs);
            }
            rhythmClock.Sample();
            float t = SongTime;
            UpdateVisuals(t);
            Spawn(t);
            if (!autoplay && !finished)
            {
                for (int lane=0;lane<4;lane++)
                {
                    if(Input.GetKeyDown(Keys[lane])) { flashes[lane]=1; TryHit(lane,t); }
                    heldLanes[lane] = Input.GetKey(Keys[lane]);
                    if(heldLanes[lane]) TryGesture(lane,t,NoteGesture.Drag);
                }
                bool mousePressed=Input.GetMouseButton(0);
                if(mousePressed && !(EventSystem.current!=null && EventSystem.current.IsPointerOverGameObject()))
                {
                    Vector3 world=playCamera.ScreenToWorldPoint(Input.mousePosition);
                    world.z=0;
                    int hovered=PickLane(world,t);
                    if(Input.GetMouseButtonDown(0))
                    {
                        mouseLane=hovered;
                        if(mouseLane>=0) { flashes[mouseLane]=1; TryHit(mouseLane,t); }
                    }
                    if(hovered>=0) TryGesture(hovered,t,NoteGesture.Drag);
                }
                if(mousePressed && mouseLane>=0) heldLanes[mouseLane]=true;
            }
            TickNotes(t); TickEffects(t); UpdateQuestion(t);
            if(Input.GetMouseButtonUp(0)) mouseLane=-1;
            progress.fillAmount = Mathf.Clamp01(t / EndTime);
            modeText.text = !finished && Time.unscaledTime<syncNoticeUntil ? syncNotice :
                autoplay && !finished ? "Auto" : "";
            if (!finished && t >= EndTime && next == chart.Count && notes.Count == 0)
                Complete();
        }

        void BuildCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) { var obj = new GameObject("Main Camera"); obj.tag="MainCamera"; cam=obj.AddComponent<Camera>(); }
            playCamera=cam;
            cam.transform.SetPositionAndRotation(new Vector3(0,0,-10),Quaternion.identity);
            cam.orthographic=true; cam.orthographicSize=5.4f;
            cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(.018f,.025f,.065f);
        }

        void BuildBackground()
        {
            for(int i=0;i<4;i++)
            {
                var haze=Sprite("Nebula",transform,glow,Alpha(colors[i],.07f),-30);
                haze.transform.localPosition=new Vector3((i-1.5f)*4,1.5f+Mathf.Sin(i)*2,0);
                haze.transform.localScale=new Vector3(9,9,1);
            }
            var random = new System.Random(128);
            for(int i=0;i<70;i++)
            {
                var star=Sprite("Starlight",transform,glow,new Color(.6f,.8f,1,.10f+(float)random.NextDouble()*.3f),-20);
                star.transform.localPosition=new Vector3((float)random.NextDouble()*20-10,(float)random.NextDouble()*11-5.5f,0);
                float size=.025f+(float)random.NextDouble()*.06f;
                star.transform.localScale=new Vector3(size,size,1);
            }
            for(int i=0;i<9;i++)
            {
                var stripe=Sprite("Horizon",transform,white,new Color(.25f,.5f,.8f,.045f),-15);
                stripe.transform.localPosition=new Vector3(0,-4.5f+i*1.15f,0);
                stripe.transform.localScale=new Vector3(25,.012f,1);
            }
        }

        void BuildLine()
        {
            line=new GameObject("Dynamic Judgment Lines").transform; line.SetParent(transform,false);
            effectMaterial=new Material(Shader.Find("Sprites/Default"));
            for(int lane=0;lane<4;lane++)
            {
                var track=new GameObject("Track "+Keys[lane]).transform; track.SetParent(line,false); tracks[lane]=track;
                BuildLaneGuides(lane,track);
                beams[lane]=Sprite("Input Light Column",track,glow,Alpha(colors[lane],0),-2);
                beams[lane].transform.localPosition=new Vector3(0,1.5f,0); beams[lane].transform.localScale=new Vector3(1.4f,4,1);
                beams[lane].enabled=false;
                var pad=Sprite("Receptor Frame",track,capsule,Alpha(colors[lane],.35f),3);
                pad.transform.localScale=new Vector3(1.12f,.23f,1);
                receptors[lane]=Sprite("Receptor",track,capsule,colors[lane],5);
                receptors[lane].transform.localScale=new Vector3(.98f,.065f,1);
                var label=new GameObject("Key "+Keys[lane]).AddComponent<TextMesh>();
                label.transform.SetParent(track,false); label.transform.localPosition=new Vector3(0,-.45f,0);
                label.text=Keys[lane].ToString(); label.anchor=TextAnchor.MiddleCenter;
                label.alignment=TextAlignment.Center; label.fontSize=48; label.characterSize=.065f;
                label.color=Alpha(colors[lane],.85f); label.GetComponent<MeshRenderer>().sortingOrder=8;
                keyLabels[lane]=label;
                BuildHitSparks(lane);
            }
            for(int i=0;i<2;i++)
            {
                var root=new GameObject("Judgment Line "+(i+1)).transform; root.SetParent(line,false); lineDecor[i]=root;
                lineGlows[i]=Sprite("Line Halo",root,glow,new Color(.3f,.8f,1,.25f),1);
                lineCores[i]=Sprite("Line Core",root,white,new Color(.7f,.95f,1,.8f),2);
            }
            for(int i=0;i<3;i++)
            {
                var ring=new GameObject("Orbital Background "+i).AddComponent<LineRenderer>(); ring.transform.SetParent(transform,false);
                ring.useWorldSpace=false; ring.loop=true; ring.positionCount=96;
                ring.sharedMaterial=effectMaterial; ring.widthMultiplier=.012f;
                ring.sortingOrder=-14;
                for(int j=0;j<96;j++)
                {
                    float angle=j*Mathf.PI*2/96;
                    ring.SetPosition(j,new Vector3(Mathf.Cos(angle)*(3.4f+i*.4f),Mathf.Sin(angle)*(3.4f+i*.4f),0));
                }
                orbitRings.Add(ring);
            }
            UpdateVisuals(0);
        }

        void UpdateVisuals(float t)
        {
            VisualPose pose;
            if(orbital)
            {
                float beat = intergalactic ? (t-BeatOffset)*Bpm/60 : VisualMotion.SongBeat(t);
                if (intergalactic && intergalacticFullBars != null) beat = 96 * Mathf.Clamp01(t/EndTime);
                pose=VisualMotion.Sample(beat,reducedMotion);
            }
            else
            {
                float motion=tutorial && !reducedMotion ? .15f : 0;
                var center=new Vector2(Mathf.Sin(Mathf.Max(0,t)*.31f)*.38f*motion,-2.55f+Mathf.Sin(Mathf.Max(0,t)*.72f)*.52f*motion);
                float angle=Mathf.Sin(Mathf.Max(0,t)*.48f)*8.5f*motion;
                pose=new VisualPose { Primary=center,Secondary=center,PrimaryAngle=angle,SecondaryAngle=angle };
            }
            for(int lane=0;lane<4;lane++)
            {
                tracks[lane].position=VisualMotion.LanePosition(pose,lane);
                tracks[lane].rotation=Quaternion.Euler(0,0,VisualMotion.LaneAngle(pose,lane));
                keyLabels[lane].transform.rotation=Quaternion.identity;
            }
            UpdateBeatGuides(t);
            float pulse=Mathf.Exp(-Mathf.Repeat(Mathf.Max(0,t-BeatOffset)*Bpm/60,1)*5);
            for(int i=0;i<2;i++)
            {
                lineDecor[i].position=i==0?(Vector3)pose.Primary:(Vector3)pose.Secondary;
                lineDecor[i].rotation=Quaternion.Euler(0,0,i==0?pose.PrimaryAngle:pose.SecondaryAngle);
                float width=i==0?Mathf.Lerp(10,3.65f,pose.Split):3.65f;
                float alpha=i==0?1:pose.Split;
                lineCores[i].enabled=lineGlows[i].enabled=alpha>0;
                if(alpha<=0) continue;
                lineCores[i].transform.localScale=new Vector3(width,.025f+pulse*.018f,1);
                lineGlows[i].transform.localScale=new Vector3(width+1,.3f+pulse*.15f,1);
                Color tint=advanced?Color.Lerp(colors[pose.Phase%4],Color.white,.55f):new Color(.7f,.95f,1);
                lineCores[i].color=Alpha(tint,.8f*alpha); lineGlows[i].color=Alpha(tint,(.18f+pulse*.08f)*alpha);
            }
            for(int i=0;i<orbitRings.Count;i++)
            {
                var ring=orbitRings[i]; ring.enabled=orbital;
                if(!orbital) continue;
                ring.transform.rotation=Quaternion.Euler(0,0,reducedMotion?i*25:t*(i%2==0?3:-4));
                ring.transform.localScale=new Vector3(1, i==1?.65f:1,1)*(1+pulse*(reducedMotion?0:.015f));
                ring.startColor=ring.endColor=Alpha(colors[(pose.Phase+i)%4],.065f+pulse*.025f);
            }
        }

        int PickLane(Vector3 world,float t)
        {
            int selected=-1; float nearest=float.MaxValue;
            for(int lane=0;lane<4;lane++)
            {
                Vector3 local=tracks[lane].InverseTransformPoint(world);
                if(Mathf.Abs(local.x)>.72f || local.y<-.8f || local.y>7) continue;
                float distance=Mathf.Abs(local.x)+Mathf.Abs(local.y)*.5f;
                foreach(Note note in notes)
                    if(note.data.lane==lane && !note.data.question.Resolved)
                        distance=Mathf.Min(distance,Mathf.Abs(local.x)+Mathf.Abs(local.y-(note.data.time-t)*TravelSpeed)*.5f);
                if(distance<nearest) { nearest=distance; selected=lane; }
            }
            return selected;
        }

        void BuildUI()
        {
            var obj=new GameObject("HUD",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster)); obj.transform.SetParent(transform,false); hud=obj;
            obj.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=obj.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080); scaler.matchWidthOrHeight=.5f;
            MakeButton(obj.transform,"Levels",.035f,.885f,.125f,.955f,new Color(.12f,.24f,.35f),ShowMenu);
            scoreText=MakeText(obj.transform,"",36,TextAnchor.MiddleRight,.78f,.89f,.965f,.96f,Color.white);
            comboText=MakeText(obj.transform,"",23,TextAnchor.MiddleRight,.78f,.83f,.965f,.89f,Lavender);
            feedbackText=MakeText(obj.transform,"",22,TextAnchor.MiddleRight,.72f,.76f,.965f,.82f,Color.white);
            MakeText(obj.transform,"Note speed",18,TextAnchor.MiddleLeft,.035f,.836f,.17f,.878f,HintColor);
            BuildSpeedControl(obj.transform,.035f,.784f,.16f,.835f,out hudSlower,out hudSpeedText,out hudFaster);
            modeText=MakeText(obj.transform,"",18,TextAnchor.MiddleLeft,.038f,.735f,.16f,.778f,new Color(.5f,.7f,.85f));
            BuildResults(obj.transform);
            questionCard=new GameObject("Question Card",typeof(RectTransform),typeof(Image));
            questionCard.transform.SetParent(obj.transform,false);
            SetRect(questionCard.GetComponent<RectTransform>(),.27f,.85f,.73f,.958f);
            var cardImage=questionCard.GetComponent<Image>();
            cardImage.color=new Color32(39,37,64,247);
            cardImage.sprite=buttonSurface; cardImage.type=Image.Type.Sliced;
            cardImage.raycastTarget=false;
            PanelImage(questionCard.transform,"Question accent",Lavender,.018f,.18f,.024f,.82f);
            questionText=MakeText(questionCard.transform,"",44,TextAnchor.MiddleCenter,0,0,1,1,Color.white);
            questionCard.SetActive(false);
            lessonText=MakeText(obj.transform,"",24,TextAnchor.MiddleCenter,.18f,.035f,.82f,.17f,new Color(.75f,.86f,.96f));
            lessonText.gameObject.name="Tutorial instruction";
            var track=new GameObject("Song Progress Track",typeof(RectTransform),typeof(Image)); track.transform.SetParent(obj.transform,false);
            SetRect(track.GetComponent<RectTransform>(),.035f,.978f,.965f,.982f);
            track.GetComponent<Image>().color=new Color(.2f,.3f,.45f,.4f);
            var fill=new GameObject("Song Progress",typeof(RectTransform),typeof(Image)); fill.transform.SetParent(track.transform,false);
            SetRect(fill.GetComponent<RectTransform>(),0,0,1,1); progress=fill.GetComponent<Image>();
            progress.sprite=white; progress.type=Image.Type.Filled; progress.fillMethod=Image.FillMethod.Horizontal;
            progress.fillOrigin=0; progress.color=Mint;
        }

        void BuildMenu()
        {
            if(FindAnyObjectByType<EventSystem>()==null)
                new GameObject("Input Events",typeof(EventSystem),typeof(StandaloneInputModule));
            menu=new GameObject("Level Select",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            menu.transform.SetParent(transform,false);
            menu.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=menu.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080); scaler.matchWidthOrHeight=.5f;
            AddWash(menu.transform,Alpha(Lavender,.22f),.29f,.14f,1.33f,1.45f);
            levelList=MenuPanel("Song list");
            var list=levelList.transform;
            AddWash(list,Alpha(Mint,.14f),-.36f,-.39f,.61f,.91f);
            BuildLevelSelectHeader(list);
            var one=MakeButton(list,"",.16f,.445f,.49f,.605f,new Color32(34,68,71,255),()=>RequestLevel(0));
            var two=MakeButton(list,"",.51f,.445f,.84f,.605f,new Color32(61,49,88,255),()=>OpenSetup(1));
            var three=MakeButton(list,"",.16f,.26f,.49f,.42f,new Color32(83,50,62,255),()=>OpenSetup(2));
            var four=MakeButton(list,"",.51f,.26f,.84f,.42f,new Color32(39,58,83,255),()=>OpenSetup(IntergalacticLevel));
            LevelCard(one,"Tutorial","Learn to play",SleeveColors[0]);
            LevelCard(two,"Basic","128 BPM · 2:00",SleeveColors[1]);
            LevelCard(three,"Orbit","144 BPM · 2:00",SleeveColors[2]);
            LevelCard(four,IntergalacticTitle,IntergalacticCardDescription(),SleeveColors[3]);
            four.interactable=intergalacticAudio!=null;
            MakeButton(list,"Audio sync",.42f,.12f,.58f,.20f,new Color(.12f,.25f,.31f),OpenCalibration);
            BuildSetup();
        }

        void BuildCalibration()
        {
            syncPanel=new GameObject("Audio Sync",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            syncPanel.transform.SetParent(transform,false); syncPanel.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            syncPanel.GetComponent<Canvas>().sortingOrder=20;
            var scaler=syncPanel.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080); scaler.matchWidthOrHeight=.5f;
            AddWash(syncPanel.transform,Alpha(Lavender,.17f),.02f,-.12f,.98f,1.17f);
            MakeText(syncPanel.transform,"AUDIO / VISUAL SYNC",42,TextAnchor.MiddleCenter,.15f,.80f,.85f,.92f,Color.white);
            MakeText(syncPanel.transform,"Follow the clicks and tap SPACE in rhythm 8 times.\nListen to one full bar first; keep tapping with the beat.",27,TextAnchor.MiddleCenter,.1f,.65f,.9f,.80f,new Color(.65f,.8f,.95f));
            var flash=new GameObject("Sync pulse",typeof(RectTransform),typeof(Image)); flash.transform.SetParent(syncPanel.transform,false);
            SetRect(flash.GetComponent<RectTransform>(),.40f,.41f,.60f,.57f); syncFlash=flash.GetComponent<Image>(); syncFlash.raycastTarget=false;
            syncStatus=MakeText(syncPanel.transform,"",27,TextAnchor.MiddleCenter,.12f,.24f,.88f,.40f,Color.white);
            MakeButton(syncPanel.transform,"FLASH EARLIER −5 ms",.12f,.14f,.36f,.22f,new Color(.13f,.24f,.36f),()=>AdjustSync(-SyncStepMs));
            MakeButton(syncPanel.transform,"FLASH LATER +5 ms",.39f,.14f,.63f,.22f,new Color(.13f,.24f,.36f),()=>AdjustSync(SyncStepMs));
            MakeButton(syncPanel.transform,"RESET",.66f,.14f,.83f,.22f,new Color(.2f,.16f,.28f),()=>{audioOffsetMs=0;syncTaps.Clear();});
            MakeButton(syncPanel.transform,"SAVE / BACK",.38f,.035f,.62f,.11f,new Color(.12f,.33f,.32f),CloseCalibration);
            MakeText(syncPanel.transform,"Or use LEFT / RIGHT until the flash and click line up. ESC saves and returns.",20,TextAnchor.MiddleCenter,.1f,.105f,.9f,.14f,new Color(.5f,.7f,.85f));
            syncPanel.SetActive(false);
        }

        void OpenCalibration()
        {
            ShowMenu(); menu.SetActive(false); syncPanel.SetActive(true); calibrating=true;
            syncTaps.Clear(); lastTapBeat=int.MinValue; calibrationStart=sound.BeginCalibration();
            rhythmClock.Reset();
        }
        void AdjustSync(int amount) { audioOffsetMs=Mathf.Clamp(audioOffsetMs+amount,-250,250); }
        void TuneDuringPlay(int amount)
        {
            AdjustSync(amount);
            PlayerPrefs.SetInt("PulseAudioOffsetMs",audioOffsetMs);
            syncDirty=true;
            syncNotice=$"Sync {audioOffsetMs:+0;-0;0} ms";
            syncNoticeUntil=Time.unscaledTime+1.8f;
        }

        void CloseCalibration()
        {
            PlayerPrefs.SetInt("PulseAudioOffsetMs",audioOffsetMs); PlayerPrefs.Save();
            calibrating=false; syncPanel.SetActive(false); ShowMenu();
        }
        void UpdateCalibration()
        {
            if(Input.GetKeyDown(KeyCode.Escape)) { CloseCalibration(); return; }
            if(Input.GetKeyDown(KeyCode.LeftArrow)) AdjustSync(-SyncStepMs);
            if(Input.GetKeyDown(KeyCode.RightArrow)) AdjustSync(SyncStepMs);
            rhythmClock.Sample();
            double elapsed=CurrentAudioTime-calibrationStart;
            int nearest=(int)Math.Round(elapsed/.6);
            if(Input.GetKeyDown(KeyCode.Space) && nearest>=4 && nearest!=lastTapBeat)
            {
                double error=elapsed-nearest*.6;
                if(Math.Abs(error)<.25)
                {
                    lastTapBeat=nearest; syncTaps.Add(error);
                    if(syncTaps.Count>=8) { audioOffsetMs=BeatTrack.CalibrationOffsetMs(syncTaps.ToArray()); syncTaps.Clear(); }
                }
            }
            float phase=Mathf.Repeat((float)(elapsed-audioOffsetMs*.001),.6f);
            float flash=elapsed<0?0:Mathf.Exp(-phase*18);
            syncFlash.color=Color.Lerp(new Color(.08f,.14f,.20f),new Color(.4f,1,.85f),flash);
            syncStatus.text=$"OFFSET {audioOffsetMs:+0;-0;0} ms\n"+(nearest<4?"LISTEN TO THE COUNT-IN":$"TAPS {syncTaps.Count} / 8  •  AUTO ESTIMATE AFTER 8")+"\nPositive offset delays the visual pulse.";
        }

        Button MakeButton(Transform parent,string label,float x1,float y1,float x2,float y2,Color color,Action action)
        {
            var obj=new GameObject(label.Length>0?label:"Level Card",typeof(RectTransform),typeof(Image),typeof(Button));
            obj.transform.SetParent(parent,false); SetRect(obj.GetComponent<RectTransform>(),x1,y1,x2,y2);
            var image=obj.GetComponent<Image>(); image.color=color;
            image.sprite=buttonSurface; image.type=Image.Type.Sliced;
            var button=obj.GetComponent<Button>(); button.targetGraphic=image;
            var palette=button.colors; palette.highlightedColor=new Color(1.3f,1.3f,1.3f); palette.pressedColor=new Color(.6f,.9f,1);
            button.colors=palette;
            if(label.Length>0) MakeText(obj.transform,label,22,TextAnchor.MiddleCenter,.02f,0,.98f,1,Color.white);
            button.onClick.AddListener(()=> { sound.Click(); action(); });
            return button;
        }

        public void StartLevel(int level)
        {
            if(!CanStartLevel(level)) return;
            CancelLoading();
            PrepareLevelChart(level);
            PrepareLevelAudio();
            EnterLevel();
        }

        bool CanStartLevel(int level) => level>=0 && level<=IntergalacticLevel &&
            (level!=IntergalacticLevel || intergalacticAudio!=null);

        void PrepareLevelChart(int level)
        {
            intergalactic=level==IntergalacticLevel;
            tutorial=level==0; advanced=level==2;
            rhythm = tutorial ? RhythmDifficulty.Easy : songRhythm[level-1];
            orbital = !tutorial && songOrbital[level-1];
            BuildChart();
        }

        void EnterLevel()
        {
            playing=true; autoplay=false;
            setupPanel.SetActive(false);
            menu.SetActive(false); hud.SetActive(true); line.gameObject.SetActive(true);
            lessonText.gameObject.SetActive(tutorial);
            BeginRun();
        }

        void ShowMenu()
        {
            CancelLoading();
            if(syncDirty) { PlayerPrefs.Save(); syncDirty=false; }
            Application.targetFrameRate=MenuFrameRate;
            playing=false; finished=false; ClearNotes(); sound.Stop();
            setupPanel.SetActive(false); levelList.SetActive(true);
            menu.SetActive(true); hud.SetActive(false); line.gameObject.SetActive(false);
            levelListOpenedAt=Time.unscaledTime;
            if(Application.isPlaying) UpdatePresentation();
        }

        void BuildChart()
        {
            chart.Clear();
            int comfort=comfortBySubject[(int)subject];
            questions = tutorial ? MathLesson.CreateTutorial() : intergalactic
                ? MathLesson.CreateQuestions(subject, comfort, IntergalacticQuestionTimes())
                : MathLesson.CreateSongQuestions(Bpm, subject, comfort);
            foreach (MathQuestion question in questions)
                for (int lane = 0; lane < 4; lane++)
                    chart.Add(new ChartNote(question.Time, lane, question.Duration, question));

            float beat = 60f / Bpm;
            if (tutorial)
            {
                AddRhythmNote(4 * beat, 0);
                AddRhythmNote(8 * beat, 2, 2 * beat);
                AddRhythmNote(14 * beat, 3, gesture: NoteGesture.Drag);
                chartEnd = 20f;
            }
            else if(intergalactic)
            {
                chartEnd=intergalacticAudio.length;
                AddIntergalacticChart();
            }
            else
            {
                AddRhythmChart();
                chartEnd = MathLesson.SongDuration;
            }
            chart.Sort((a,b)=>a.time.CompareTo(b.time));
            for (int i=1;i<chart.Count;i++)
            {
                var a=chart[i-1]; var b=chart[i];
                if (a.bonus && b.bonus && a.time==b.time) {
                    a.chordPartner=b; b.chordPartner=a;
                }
            }
        }

        void AddRhythmNote(float time, int lane, float duration = 0, NoteGesture gesture = NoteGesture.Tap)
        {
            var note = new MathQuestion("", 0, lane, time, duration, gesture);
            chart.Add(new ChartNote(time, lane, duration, note, true));
        }

        void UpdateQuestion(float t)
        {
            if (finished) return;
            float leadTime = tutorial ? 3f : intergalactic ? IntergalacticMathLead : MathLesson.EquationLeadTime;
            MathQuestion current = null;
            foreach(var question in questions)
            {
                if(!question.Resolved && t>=question.Time-leadTime && t<=question.Time+MissLimit)
                {
                    current=question;
                    break;
                }
            }
            if(current!=displayedQuestion)
            {
                displayedQuestion=current;
                questionCard.SetActive(current!=null);
                questionText.text=current==null ? "" : tutorial ? current.Prompt : $"<size=24>{current.Instruction}</size>\n{current.Prompt}";
            }
            if (!tutorial) return;

            if (t < 4f)
                lessonText.text = "Press D, F, J, or K, or click a lane when its note reaches the line.";
            else if (t < 7f)
                lessonText.text = "Hold the key or mouse button until the tail reaches the line.";
            else if (t < 10f)
                lessonText.text = "For a diamond note, hold the lane before it reaches the line.";
            else if (t < 15f)
                lessonText.text = "Solve the equation and hit the note with the correct answer.";
            else
                lessonText.text = "A wrong answer costs 500 points and breaks your combo.\nEsc opens Levels. R retries. C opens audio sync.";
        }

        void Spawn(float t)
        {
            // Keep the original drag preparation window available even at high scroll speeds.
            float lookAhead=Mathf.Max(LeadIn,LaneLength/TravelSpeed);
            while(next<chart.Count && chart[next].time-t<=lookAhead)
                notes.Add(AcquireNote(chart[next++]));
        }

        void TickNotes(float t)
        {
            float speed=TravelSpeed;
            for(int i=notes.Count-1;i>=0;i--)
            {
                Note n=notes[i];
                bool correct=n.data.lane==n.data.question.CorrectLane;
                if(n.data.question.Resolved && !n.started) { Remove(i); continue; }
                if(!n.started && autoplay && correct && t>=n.data.time) Begin(n,"PERFECT",1000);
                if(n.started && n.hold!=null)
                {
                    var state=n.hold.Tick(t,autoplay||heldLanes[n.data.lane]);
                    if(state==HoldTracker.Result.Complete) { Judge(n,"Held",1000,true); Remove(i); continue; }
                    if(state==HoldTracker.Result.Broken) { brokenHolds++; Fail(n,"Hold break",1); Remove(i); continue; }
                    flashes[n.data.lane]=.75f;
                }
                if(!n.started && t>n.data.time+MissLimit)
                {
                    if(correct) { n.data.question.Resolve(); Fail(n,n.data.bonus ? "Miss" : $"Miss · Answer {n.data.question.Answer}",n.data.duration>0?2:1); }
                    Remove(i); continue;
                }
                if(n.started && n.hold==null) { Remove(i); continue; }
                float y=n.started?0:(n.data.time-t)*speed;
                bool visible=y<=LaneLength;
                if (n.obj.activeSelf!=visible) n.obj.SetActive(visible);
                if(!visible) continue;
                n.transform.localPosition=new Vector3(0,y,0);
                if (n.chordLink!=null) UpdateChordLink(n,y);
                if(n.answer!=null) n.answer.transform.rotation=Quaternion.identity;
                if(n.tail!=null) UpdateHoldRibbon(n,t,speed);
            }
        }

        void TryHit(int lane,float t) { TryGesture(lane,t,NoteGesture.Tap); }

        void TryGesture(int lane,float t,NoteGesture gesture)
        {
            Note best=null; float error=float.MaxValue;
            foreach(Note n in notes)
            {
                if(n.started||n.data.question.Resolved||n.data.lane!=lane) continue;
                float e=Mathf.Abs(n.data.time-t);
                if(e<error) { error=e; best=n; }
            }
            if(best!=null && best.data.question.Gesture==NoteGesture.Drag && gesture==NoteGesture.Tap && error<=LeadIn)
                return;
            bool matching=best!=null && (best.data.question.Gesture==gesture || (gesture==NoteGesture.Tap && best.data.question.Gesture==NoteGesture.Hold));
            // Sustained input only collects drag notes.
            if(gesture!=NoteGesture.Tap && (!matching||error>HitWindow)) return;
            if(gesture==NoteGesture.Drag && t<best.data.time) return;
            if(best==null || error>HitWindow || !matching)
            {
                bool sustaining=notes.Exists(n=>n.started&&n.hold!=null&&n.data.lane==lane);
                if(!sustaining && chart.Count>0 && t>=chart[0].time-HitWindow && t<EndTime)
                    Penalty("Off beat",100,0);
                return;
            }
            if(lane!=best.data.question.CorrectLane)
            {
                best.data.question.Resolve(lane);
                Penalty($"Wrong · Answer {best.data.question.Answer}",500,best.data.duration>0?2:1);
                return;
            }
            string label=error<=PerfectLimit?"PERFECT":error<=GoodLimit?"GOOD":"BAD";
            Begin(best,label,error<=PerfectLimit?1000:error<=GoodLimit?650:250);
        }

        void Begin(Note n,string label,int points)
        {
            n.started=true; n.data.question.Resolve(n.data.lane,autoplay);
            if (!n.data.bonus) correctAnswers++;
            if(n.hold!=null)
            {
                n.hold.Begin();
                n.tail.color=Alpha(colors[n.data.lane],.65f);
                n.head.color=Color.Lerp(colors[n.data.lane],Color.white,.45f);
            }
            Judge(n,label,points);
        }

        void Judge(Note n,string label,int points,bool released=false)
        {
            score+=points; earnedPoints+=points; judgments++; if(points==1000) perfectCount++;
            combo++; maxCombo=Mathf.Max(combo,maxCombo); comboAt=Time.unscaledTime;
            flashes[n.data.lane]=1;
            Burst(n.data.lane,released);
            Feedback(label,points==1000?colors[n.data.lane]:points==650?new Color(.5f,1,.65f):new Color(1,.65f,.3f));
            sound.Hit(n.data.question.Gesture,released,points); UpdateHud();
        }

        void Fail(Note n,string label,int count)
        {
            flashes[n.data.lane]=.3f; Penalty(label,250,count);
        }

        void Penalty(string label,int points,int count)
        {
            score=Mathf.Max(0,score-points); combo=0; judgments+=count; mistakes++;
            sound.Wrong(); Feedback(label,new Color(1,.32f,.4f)); UpdateHud();
        }

        void Remove(int i) { RecycleNote(notes[i]); notes.RemoveAt(i); }

        void Burst(int lane,bool release)
        {
            if(!Application.isPlaying) return;
            Color color=colors[lane];
            if(release)
            {
                var tint=Color.Lerp(color,Color.white,.68f);
                AddEffect(lane,capsule,Alpha(tint,.82f),18,new Vector3(1.18f,.065f,1),.27f);
            }
            AddEffect(lane,glow,Alpha(color,.65f),17,new Vector3(1.8f,1.8f,1),.23f);
            if(!reducedMotion) EmitSparks(lane,release?14:10,1,color);
        }

        void TickEffects(float t)
        {
            float dt=Time.unscaledDeltaTime;
            for(int i=effects.Count-1;i>=0;i--)
            {
                Effect e=effects[i]; e.age+=dt;
                if(e.age>=e.life) { RecycleEffect(e); effects.RemoveAt(i); continue; }
                float p=e.age/e.life;
                e.transform.localScale=e.scale*(reducedMotion ? 1 : 1+p*1.7f);
                e.sprite.color=Alpha(e.color,e.color.a*(1-p)*(1-p));
            }
            for(int i=0;i<4;i++)
            {
                if(flashes[i]==0 && !beams[i].enabled) continue;
                flashes[i]=Mathf.MoveTowards(flashes[i],0,dt*4);
                beams[i].enabled=flashes[i]>0;
                beams[i].color=Alpha(colors[i],flashes[i]*.4f);
                receptors[i].color=Color.Lerp(colors[i],Color.white,flashes[i]*.8f);
                receptors[i].transform.localScale=new Vector3(.98f+flashes[i]*.16f,.065f+flashes[i]*.075f,1);
            }
            float pulse=Mathf.Exp(-(Time.unscaledTime-comboAt)*12)*.12f;
            if(pulse>.0001f || comboText.transform.localScale!=Vector3.one)
                comboText.transform.localScale=Vector3.one*(1+(pulse>.0001f?pulse:0));
            if(!finished && feedbackText.color.a>0)
            {
                float age=Time.unscaledTime-feedbackAt;
                feedbackText.color=Alpha(feedbackText.color,Mathf.Clamp01(1-(age-.4f)*2));
                feedbackText.rectTransform.anchoredPosition=new Vector2(0,Mathf.Clamp(age,0,.5f)*14);
            }
        }

        void Feedback(string label,Color color)
        { feedbackText.text=label; feedbackText.color=color; feedbackAt=Time.unscaledTime; }

        void UpdateHud()
        {
            scoreText.text=score.ToString("N0");
            comboText.text=combo>0?$"{combo} combo":"";
        }

        void Complete()
        {
            Application.targetFrameRate=MenuFrameRate;
            finished=true; sound.Stop(); resultButtons.SetActive(true);
            displayedQuestion=null;
            questionCard.SetActive(false); questionText.text=""; lessonText.text="";
            feedbackText.text="";
            float accuracy=judgments==0?0:100f*earnedPoints/(judgments*1000);
            string rank=accuracy>=98?"S":accuracy>=90?"A":accuracy>=80?"B":"C";
            rankLetter.text=rank;
            resultText.text=$"{accuracy:0.0}% accuracy\n<size=24>{maxCombo} best combo\n{correctAnswers} / {questions.Count} math answers correct</size>";
            RevealResults();
        }

        void ClearNotes()
        {
            foreach(Note n in notes) RecycleNote(n);
            foreach(Effect e in effects) RecycleEffect(e);
            foreach(var sparks in hitSparks) sparks.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            notes.Clear(); effects.Clear(); Array.Clear(flashes,0,4); mouseLane=-1;
            Array.Clear(heldLanes,0,heldLanes.Length);
        }

        void Restart()
        {
            PrepareLevelAudio();
            BeginRun();
        }

        void BeginRun()
        {
            Application.targetFrameRate=GameplayFrameRate;
            syncNoticeUntil=0;
            ClearNotes();
            foreach(ChartNote note in chart) note.question.ResetAttempt();
            next=score=combo=maxCombo=judgments=perfectCount=brokenHolds=mistakes=earnedPoints=correctAnswers=0;
            finished=false; resultText.text="";
            resultButtons.SetActive(false); resultsGroup.gameObject.SetActive(false);
            progress.fillAmount=0;
            // Schedule music and chart against the same DSP origin.
            songStartDSP=AudioSettings.dspTime+Delay;
            sound.Begin(songStartDSP,Bpm,intergalactic?intergalacticAudio:null);
            rhythmClock.Reset(); UpdateVisuals(-Delay);
            feedbackText.text=""; UpdateHud(); UpdateQuestion(-Delay);
        }

        void PrepareLevelAudio()
        {
            if(intergalactic) return;
            var targets=new HashSet<float>();
            foreach(ChartNote note in chart)
                if(note.lane==note.question.CorrectLane)
                {
                    targets.Add(note.time);
                    if(note.duration>0) targets.Add(note.End);
                }
            var cueTimes=new List<float>(targets);
            cueTimes.Sort();
            sound.Prepare(Bpm,chartEnd,advanced,cueTimes.ToArray());
        }

        SpriteRenderer Sprite(string name,Transform parent,Sprite sprite,Color color,int order)
        {
            var obj=new GameObject(name); obj.transform.SetParent(parent,false);
            var renderer=obj.AddComponent<SpriteRenderer>(); renderer.sprite=sprite; renderer.color=color; renderer.sortingOrder=order;
            return renderer;
        }

        static Sprite MakeTexture(int kind)
        {
            int size=kind==0?1:64;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false); tex.name="Original procedural sprite "+kind;
            tex.wrapMode=TextureWrapMode.Clamp; tex.filterMode=FilterMode.Bilinear;
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                float px=(x+.5f)/size*2-1, py=(y+.5f)/size*2-1;
                float a=1;
                if(kind==1)
                {
                    float dx=Mathf.Max(Mathf.Abs(px)-.72f,0), dy=Mathf.Max(Mathf.Abs(py)-.72f,0);
                    a=1-Mathf.SmoothStep(.24f,.29f,Mathf.Sqrt(dx*dx+dy*dy));
                }
                if(kind==2) a=Mathf.Pow(Mathf.Clamp01(1-Mathf.Sqrt(px*px+py*py)),2);
                tex.SetPixel(x,y,new Color(1,1,1,a));
            }
            tex.Apply(); return UnityEngine.Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f),size);
        }

        static Text MakeText(Transform parent,string value,int size,TextAnchor alignment,float x1,float y1,float x2,float y2,Color color)
        {
            var obj=new GameObject(value.Length>0?value:"HUD Label",typeof(RectTransform),typeof(Text)); obj.transform.SetParent(parent,false);
            Text text=obj.GetComponent<Text>(); text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text=value; text.fontSize=size; text.fontStyle=FontStyle.Bold; text.alignment=alignment; text.color=color;
            text.horizontalOverflow=HorizontalWrapMode.Overflow; text.verticalOverflow=VerticalWrapMode.Overflow;
            text.raycastTarget=false; SetRect(text.rectTransform,x1,y1,x2,y2); return text;
        }
        static void SetRect(RectTransform rect,float x1,float y1,float x2,float y2)
        { rect.anchorMin=new Vector2(x1,y1); rect.anchorMax=new Vector2(x2,y2); rect.offsetMin=rect.offsetMax=Vector2.zero; }
        static Color Alpha(Color color,float a) { color.a=a; return color; }
        static float LaneX(int lane) => (lane-1.5f)*1.55f;

        sealed class ChartNote
        {
            public readonly float time,duration; public readonly int lane; public readonly MathQuestion question; public readonly bool bonus;
            public ChartNote chordPartner;
            public float End => time+duration;
            public ChartNote(float time,int lane,float duration,MathQuestion question,bool bonus=false) { this.time=time; this.lane=lane; this.duration=duration; this.question=question; this.bonus=bonus; }
        }
    }
}
