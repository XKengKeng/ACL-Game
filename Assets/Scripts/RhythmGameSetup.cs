using UnityEngine;
using UnityEngine.UI;

namespace RhythmMilestone
{
    public enum RhythmDifficulty { Easy, Normal, Hard, Expert, Master }

    public sealed partial class RhythmGamePrototype
    {
        GameObject levelList, setupPanel;
        Text setupTitle, rhythmHint, comfortHint;
        Slider comfortSlider;
        Text setupSpeedText, hudSpeedText;
        Button setupSlower, setupFaster, hudSlower, hudFaster;
        const int MinSpeedStep = 2, MaxSpeedStep = 12;
        int speedStep = 4;
        float SpeedMultiplier => speedStep * .25f;
        readonly Button[] rhythmButtons = new Button[5], subjectButtons = new Button[2];
        Button standardButton, orbitalButton;
        readonly bool[] songOrbital = { false, true, false };
        bool orbital;
        readonly RhythmDifficulty[] songRhythm = { RhythmDifficulty.Normal, RhythmDifficulty.Hard, RhythmDifficulty.Normal };
        readonly int[] comfortBySubject = { 0, 0 };
        RhythmDifficulty rhythm;
        MathSubject subject;
        int setupLevel;

        static readonly Color PanelColor = new Color32(29,32,54,255);
        static readonly Color InactiveColor = new Color32(53,59,82,255);
        static readonly Color SelectedColor = new Color32(41,102,101,255);
        static readonly Color RhythmSelection = new Color32(92,75,132,255);
        static readonly Color HintColor = new Color32(200,205,222,255);
        static readonly string[] RhythmHints = {
            "Spaced single taps.",
            "Quarter notes, holds and offbeat taps.",
            "Eighth-note runs, short bursts and drags.",
            "Two-key chords and sixteenth-note bursts. Use D / F / J / K.",
            "Lv. 29 target · Sustained sixteenths and chord accents. Use D / F / J / K."
        };
        static readonly string[,] TopicHints = {
            { "Small coefficients", "Medium coefficients", "Large coefficients" },
            { "Shape perimeters", "Areas and angles", "Missing sides and heights" }
        };

        GameObject MenuPanel(string name)
        {
            var panel = new GameObject(name, typeof(RectTransform));
            panel.transform.SetParent(menu.transform, false);
            SetRect((RectTransform)panel.transform, 0, 0, 1, 1);
            return panel;
        }

        static Image PanelImage(Transform parent, string name, Color color, float x1, float y1, float x2, float y2)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var image = obj.GetComponent<Image>();
            SetRect(image.rectTransform, x1, y1, x2, y2);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        void BuildSetup()
        {
            setupPanel = MenuPanel("Level setup");
            var card = PanelImage(setupPanel.transform, "Settings", PanelColor, .17f,.075f,.83f,.925f).transform;
            setupMotion=card.gameObject.AddComponent<CanvasGroup>();
            PanelImage(card,"Song header",new Color32(45,43,71,255),0,.836f,1,1);
            PanelImage(card,"Header rule",Alpha(Lavender,.53f),0,.832f,1,.836f);
            setupTitle = MakeText(card,"",52,TextAnchor.MiddleLeft,.075f,.84f,.72f,.965f,Color.white);
            MakeButton(card,"Back",.79f,.865f,.925f,.935f,InactiveColor,ShowMenu);
            MakeText(card,"Rhythm difficulty",28,TextAnchor.MiddleLeft,.075f,.775f,.925f,.84f,Lavender);
            for (int i = 0; i < rhythmButtons.Length; i++)
            {
                var choice = (RhythmDifficulty)i;
                float x = .075f + .172f*i;
                rhythmButtons[i] = MakeButton(card,choice.ToString(),x,.69f,x+.162f,.775f,InactiveColor,() => {
                    songRhythm[setupLevel-1] = choice;
                    RefreshSetup();
                });
            }
            rhythmHint = MakeText(card,"",21,TextAnchor.MiddleLeft,.075f,.63f,.925f,.69f,HintColor);
            MakeText(card,"Lane mode",26,TextAnchor.MiddleLeft,.075f,.56f,.5f,.63f,Color.white);
            standardButton = MakeButton(card,"Standard",.075f,.485f,.275f,.56f,InactiveColor,() => SetOrbital(false));
            orbitalButton = MakeButton(card,"Orbital",.285f,.485f,.485f,.56f,InactiveColor,() => SetOrbital(true));
            MakeText(card,"Note speed",26,TextAnchor.MiddleLeft,.56f,.56f,.925f,.63f,Color.white);
            BuildSpeedControl(card,.56f,.485f,.925f,.56f,out setupSlower,out setupSpeedText,out setupFaster);
            MakeText(card,"Math subject",28,TextAnchor.MiddleLeft,.075f,.40f,.925f,.475f,Mint);
            for (int i = 0; i < subjectButtons.Length; i++)
            {
                var choice = (MathSubject)i;
                float x = .075f + .435f*i;
                subjectButtons[i] = MakeButton(card,choice.ToString(),x,.325f,x+.415f,.402f,InactiveColor,() => {
                    subject = choice;
                    RefreshSetup();
                });
            }
            MakeText(card,"How comfortable are you?",28,TextAnchor.MiddleLeft,.075f,.243f,.925f,.32f,Color.white);
            comfortSlider = BuildComfortSlider(card);
            MakeText(card,"New to this",20,TextAnchor.MiddleLeft,.075f,.135f,.34f,.185f,HintColor);
            MakeText(card,"Practicing",20,TextAnchor.MiddleCenter,.38f,.135f,.62f,.185f,HintColor);
            MakeText(card,"Confident",20,TextAnchor.MiddleRight,.66f,.135f,.925f,.185f,HintColor);
            comfortHint = MakeText(card,"",22,TextAnchor.MiddleLeft,.075f,.05f,.66f,.14f,HintColor);
            setupPlay=MakeButton(card,"Play",.685f,.045f,.925f,.145f,SelectedColor,() => RequestLevel(setupLevel));
            setupPanel.SetActive(false);
        }

        Slider BuildComfortSlider(Transform card)
        {
            var area = PanelImage(card,"Math comfort",Color.clear,.075f,.184f,.925f,.245f);
            area.raycastTarget = true;
            var slider = area.gameObject.AddComponent<Slider>();
            slider.minValue = 0;
            slider.maxValue = 2;
            slider.wholeNumbers = true;
            var rail = PanelImage(area.transform,"Rail",InactiveColor,.013f,.43f,.987f,.57f);
            var fill = PanelImage(rail.transform,"Progress",Mint,0,0,1,1);
            var handleArea = PanelImage(area.transform,"Handle area",Color.clear,.013f,0,.987f,1);
            var handle = PanelImage(handleArea.transform,"Handle",Color.white,0,.19f,0,.81f);
            handle.rectTransform.sizeDelta = new Vector2(18,0);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.onValueChanged.AddListener(value => {
                comfortBySubject[(int)subject] = (int)value;
                RefreshSetup();
            });
            return slider;
        }

        void OpenSetup(int level)
        {
            setupLevel = level;
            levelList.SetActive(false);
            setupPanel.SetActive(true);
            setupOpenedAt=Time.unscaledTime;
            RefreshSetup();
            if(Application.isPlaying) UpdatePresentation();
        }

        void SetOrbital(bool value)
        {
            songOrbital[setupLevel-1] = value;
            RefreshSetup();
        }

        void BuildSpeedControl(Transform parent,float x1,float y1,float x2,float y2,out Button slower,out Text value,out Button faster)
        {
            float width=(x2-x1)*.27f;
            slower=MakeButton(parent,"−",x1,y1,x1+width,y2,InactiveColor,()=>ChangeSpeed(-1));
            faster=MakeButton(parent,"+",x2-width,y1,x2,y2,InactiveColor,()=>ChangeSpeed(1));
            value=MakeText(parent,"",23,TextAnchor.MiddleCenter,x1+width,y1,x2-width,y2,Color.white);
        }

        void ChangeSpeed(int direction)
        {
            speedStep=Mathf.Clamp(speedStep+direction,MinSpeedStep,MaxSpeedStep);
            RefreshSpeedControls();
            if (Application.isPlaying) {
                PlayerPrefs.SetInt("PulseNoteSpeedStep",speedStep);
                PlayerPrefs.Save();
            }
        }

        void RefreshSpeedControls()
        {
            setupSpeedText.text=hudSpeedText.text=$"{SpeedMultiplier:0.##}×";
            setupSlower.interactable=hudSlower.interactable=speedStep>MinSpeedStep;
            setupFaster.interactable=hudFaster.interactable=speedStep<MaxSpeedStep;
        }

        void RefreshSetup()
        {
            setupTitle.text = LevelTitle(setupLevel);
            setupTitle.color = SleeveColors[setupLevel];
            int difficulty = (int)songRhythm[setupLevel-1];
            int field = (int)subject;
            int comfort = comfortBySubject[field];
            if(!Application.isPlaying) AnimateSetupChoices(1);
            rhythmHint.text = RhythmHints[difficulty];
            comfortSlider.SetValueWithoutNotify(comfort);
            comfortHint.text = TopicHints[field,comfort];
        }
    }
}
