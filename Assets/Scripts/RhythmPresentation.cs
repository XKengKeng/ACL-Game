using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RhythmMilestone
{
    public sealed partial class RhythmGamePrototype
    {
        sealed class CardMotion
        {
            public Button Button;
            public CanvasGroup Group;
            public Image Accent;
            public float Focus;
        }

        readonly List<CardMotion> levelCards = new List<CardMotion>(4);
        CanvasGroup levelHeading, setupMotion, resultsGroup, loadingGroup;
        Button setupPlay;
        GameObject resultSummary, answerReview;
        Text rankLetter, reviewPosition, reviewPrompt, reviewChoice, reviewSolution;
        Sprite buttonSurface, recordSleeve;
        Button previousAnswer, nextAnswer;
        int reviewIndex;
        RectTransform[] menuNotes, loadingNotes;
        Text loadingTitle, loadingDetails, loadingStatus;
        Image loadingProgress;
        Coroutine loadingRoutine;
        float levelListOpenedAt, setupOpenedAt, resultsOpenedAt, loadingOpenedAt;
        float loadingTarget, loadingFadeAt;
        bool fadingLoading;

        static readonly Color LoadingBackground = new Color32(17, 20, 43, 255);
        static readonly Color Mint = new Color32(134, 225, 204, 255);
        static readonly Color Lavender = new Color32(196, 181, 243, 255);
        static readonly Color Peach = new Color32(247, 178, 150, 255);
        static readonly Color[] SleeveColors = { Mint, Lavender, Peach, new Color32(147,194,234,255) };

        void AddWash(Transform parent,Color color,float x1,float y1,float x2,float y2)
        {
            PanelImage(parent,"Soft light",color,x1,y1,x2,y2).sprite=glow;
        }

        // One shared print, tinted like a different sleeve for each song.
        static Sprite MakeRecordSleeve()
        {
            const int size=192;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true);
            texture.name="Record sleeve print";
            texture.wrapMode=TextureWrapMode.Clamp;
            texture.filterMode=FilterMode.Trilinear;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float dx=(x+.5f)/size-.5f, dy=(y+.5f)/size-.5f;
                float r=Mathf.Sqrt(dx*dx+dy*dy);
                float paper=.78f+.16f*(dy-dx);
                float shine=Mathf.Pow(Mathf.Abs((dx*.69f+dy*.72f)/Mathf.Max(r,.001f)),7);
                float vinyl=.13f+.32f*shine+.065f*(1+Mathf.Cos(r*280));
                float print=Mathf.Lerp(vinyl,paper,Mathf.InverseLerp(.407f,.414f,r));
                print=Mathf.Lerp(.93f,print,Mathf.InverseLerp(.123f,.130f,r));
                print=Mathf.Lerp(.16f,print,Mathf.InverseLerp(.016f,.022f,r));
                pixels[y*size+x]=new Color(print,print,Mathf.Min(1,print+.035f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return UnityEngine.Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        }

        static string LevelTitle(int level)
        {
            switch (level)
            {
                case 0: return "Tutorial";
                case 1: return "Basic";
                case 2: return "Orbit";
                default: return IntergalacticTitle;
            }
        }

        void BuildLevelSelectHeader(Transform parent)
        {
            var heading = PanelImage(parent, "Level heading", Color.clear, .16f,.645f,.84f,.90f);
            levelHeading = heading.gameObject.AddComponent<CanvasGroup>();
            MakeText(heading.transform, "Pulse", 100, TextAnchor.MiddleLeft, 0,.34f,.66f,.98f,Color.white);
            MakeText(heading.transform, "Choose a level", 27, TextAnchor.MiddleLeft, 0,.025f,.64f,.34f,Mint);
            PanelImage(heading.transform, "Title accent", Mint, 0,0,.07f,.011f);
            menuNotes = BuildLaneMotif(heading.transform, .76f,.07f,.99f,.92f);
        }

        void LevelCard(Button button, string title, string description, Color color)
        {
            Transform parent = button.transform;
            AddWash(parent,Alpha(color,.20f),.02f,0,.98f,1);
            var artwork=PanelImage(parent,"Record sleeve",color,.025f,.11f,.265f,.89f);
            artwork.sprite=recordSleeve;
            artwork.preserveAspect=true;
            var accent = PanelImage(parent,"Card accent",Alpha(color,.74f),.30f,.19f,.36f,.205f);
            MakeText(parent,title,36,TextAnchor.MiddleLeft,.30f,.49f,.97f,.86f,Color.white);
            var detail = MakeText(parent,description,21,TextAnchor.MiddleLeft,.30f,.235f,.96f,.51f,Color.Lerp(color,Color.white,.45f));
            detail.resizeTextForBestFit = true;
            detail.horizontalOverflow = HorizontalWrapMode.Wrap;
            detail.resizeTextMinSize = 16;
            detail.resizeTextMaxSize = 21;
            levelCards.Add(new CardMotion {
                Button=button, Group=button.gameObject.AddComponent<CanvasGroup>(), Accent=accent
            });
        }

        RectTransform[] BuildLaneMotif(Transform parent, float x1, float y1, float x2, float y2)
        {
            var field = PanelImage(parent,"Rhythm lanes",new Color(.13f,.27f,.49f,.28f),x1,y1,x2,y2).transform;
            var bloom = PanelImage(field,"Rhythm lanes glow",new Color(.24f,.55f,.95f,.25f),0,0,1,1);
            bloom.sprite=glow;
            PanelImage(field,"Judgment line",Alpha(Mint,.64f),.10f,.15f,.90f,.162f);
            var drops = new RectTransform[4];
            for (int lane = 0; lane < drops.Length; lane++)
            {
                float x = .20f + lane * .20f;
                PanelImage(field,"Lane",Alpha(colors[lane],.27f),x-.005f,.15f,x+.005f,.89f);
                PanelImage(field,"Receptor",Alpha(colors[lane],.72f),x-.065f,.13f,x+.065f,.177f);
                drops[lane] = PanelImage(field,"Falling note",colors[lane],x-.053f,.48f,x+.053f,.525f).rectTransform;
            }
            return drops;
        }

        void BuildLoadingScreen()
        {
            var screen = new GameObject("Level Loading",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(CanvasGroup));
            screen.transform.SetParent(transform,false);
            var canvas = screen.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = screen.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.matchWidthOrHeight = .5f;
            loadingGroup = screen.GetComponent<CanvasGroup>();
            var backdrop = PanelImage(screen.transform,"Loading backdrop",LoadingBackground,0,0,1,1);
            backdrop.raycastTarget = true;
            var halo = PanelImage(screen.transform,"Loading glow",new Color(.13f,.42f,.68f,.26f),.17f,.1f,.83f,.91f);
            halo.sprite = glow;
            loadingNotes = BuildLaneMotif(screen.transform,.432f,.545f,.568f,.78f);
            loadingTitle = MakeText(screen.transform,"",55,TextAnchor.MiddleCenter,.14f,.427f,.86f,.536f,Color.white);
            loadingDetails = MakeText(screen.transform,"",24,TextAnchor.MiddleCenter,.18f,.377f,.82f,.435f,HintColor);
            var track = PanelImage(screen.transform,"Loading track",new Color(.095f,.18f,.29f),.355f,.326f,.645f,.334f);
            loadingProgress = PanelImage(track.transform,"Loading progress",Mint,0,0,1,1);
            loadingProgress.sprite = white;
            loadingProgress.type = Image.Type.Filled;
            loadingProgress.fillMethod = Image.FillMethod.Horizontal;
            loadingStatus = MakeText(screen.transform,"",22,TextAnchor.MiddleCenter,.27f,.258f,.73f,.321f,HintColor);
            screen.SetActive(false);
        }

        void RequestLevel(int level)
        {
            if (loadingRoutine != null || !CanStartLevel(level)) return;
            if (!Application.isPlaying)
            {
                StartLevel(level);
                return;
            }
            loadingOpenedAt = Time.unscaledTime;
            loadingGroup.alpha = 1;
            loadingGroup.blocksRaycasts = true;
            loadingTarget = .12f;
            loadingProgress.fillAmount = 0;
            loadingTitle.text = LevelTitle(level);
            loadingDetails.text = level == 0 ? "" :
                $"{songRhythm[level-1]}  ·  {(songOrbital[level-1] ? "Orbital" : "Standard")}  ·  {subject}";
            loadingStatus.text = "Preparing chart…";
            loadingGroup.gameObject.SetActive(true);
            menu.SetActive(false);
            loadingRoutine = StartCoroutine(LoadLevel(level));
        }

        IEnumerator LoadLevel(int level)
        {
            // Present the loader before either synchronous preparation step.
            yield return null;
            PrepareLevelChart(level);
            loadingTarget = .48f;
            loadingStatus.text = "Preparing audio…";
            yield return null;
            PrepareLevelAudio();
            loadingTarget = 1;
            loadingStatus.text = "Ready";

            while (Time.unscaledTime - loadingOpenedAt < .48f || loadingProgress.fillAmount < .98f)
                yield return null;

            loadingProgress.fillAmount = 1;
            loadingGroup.blocksRaycasts = false;
            fadingLoading = true;
            loadingFadeAt = Time.unscaledTime;
            loadingRoutine = null;
            EnterLevel();
        }

        void CancelLoading()
        {
            if (loadingRoutine != null) StopCoroutine(loadingRoutine);
            loadingRoutine = null;
            fadingLoading = false;
            loadingGroup.gameObject.SetActive(false);
        }

        void BuildResults(Transform parent)
        {
            var layer = PanelImage(parent,"Results",new Color(.01f,.016f,.041f,.64f),0,0,1,1);
            resultsGroup = layer.gameObject.AddComponent<CanvasGroup>();
            var card = PanelImage(layer.transform,"Rank panel",PanelColor,.23f,.20f,.77f,.72f);
            resultSummary = card.gameObject;
            AddWash(card.transform,Alpha(Lavender,.18f),0,.02f,.98f,.99f);
            PanelImage(card.transform,"Rank accent",Lavender,0,.992f,1,1);
            var rankTile=PanelImage(card.transform,"Rank tile",new Color32(62,53,91,255),.12f,.49f,.35f,.88f);
            MakeText(rankTile.transform,"Rank",22,TextAnchor.MiddleCenter,0,.71f,1,.96f,Lavender);
            rankLetter=MakeText(rankTile.transform,"",86,TextAnchor.MiddleCenter,0,.03f,1,.75f,Color.white);
            resultText = MakeText(card.transform,"",32,TextAnchor.MiddleLeft,.40f,.46f,.96f,.91f,Color.white);
            resultButtons = new GameObject("Result Actions",typeof(RectTransform));
            resultButtons.transform.SetParent(card.transform,false);
            SetRect(resultButtons.GetComponent<RectTransform>(),0,0,1,1);
            MakeButton(resultButtons.transform,"Review answers",.12f,.27f,.88f,.41f,new Color(.09f,.31f,.32f),OpenAnswerReview);
            MakeButton(resultButtons.transform,"Retry",.12f,.08f,.48f,.22f,new Color(.10f,.3f,.4f),Restart);
            MakeButton(resultButtons.transform,"Level select",.52f,.08f,.88f,.22f,new Color(.2f,.16f,.35f),ShowMenu);
            var review = PanelImage(layer.transform,"Answer review",PanelColor,.20f,.17f,.80f,.79f);
            answerReview = review.gameObject;
            AddWash(review.transform,Alpha(Mint,.11f),.02f,.03f,.98f,.99f);
            PanelImage(review.transform,"Review accent",Mint,0,.99f,1,1);
            reviewPosition = MakeText(review.transform,"",24,TextAnchor.MiddleLeft,.07f,.81f,.93f,.94f,Mint);
            reviewPrompt = MakeText(review.transform,"",36,TextAnchor.MiddleLeft,.07f,.58f,.93f,.82f,Color.white);
            PanelImage(review.transform,"Answer band",new Color32(44,51,78,255),.07f,.46f,.93f,.57f);
            reviewChoice = MakeText(review.transform,"",26,TextAnchor.MiddleLeft,.09f,.46f,.91f,.57f,Color.white);
            reviewSolution = MakeText(review.transform,"",25,TextAnchor.MiddleLeft,.07f,.25f,.93f,.45f,HintColor);
            reviewPrompt.horizontalOverflow = reviewSolution.horizontalOverflow = HorizontalWrapMode.Wrap;
            previousAnswer = MakeButton(review.transform,"Previous",.07f,.07f,.31f,.21f,InactiveColor,()=>ShowAnswer(reviewIndex-1));
            MakeButton(review.transform,"Results",.36f,.07f,.64f,.21f,SelectedColor,CloseAnswerReview);
            nextAnswer = MakeButton(review.transform,"Next",.69f,.07f,.93f,.21f,InactiveColor,()=>ShowAnswer(reviewIndex+1));
            resultButtons.SetActive(false);
            layer.gameObject.SetActive(false);
        }

        void RevealResults()
        {
            CloseAnswerReview();
            resultsOpenedAt=Time.unscaledTime;
            resultsGroup.alpha=Application.isPlaying && !reducedMotion ? 0 : 1;
            resultsGroup.gameObject.SetActive(true);
        }

        void OpenAnswerReview()
        {
            if (questions.Count == 0) return;
            resultSummary.SetActive(false);
            answerReview.SetActive(true);
            int firstMiss = questions.FindIndex(q => q.SelectedLane != q.CorrectLane);
            ShowAnswer(Mathf.Max(0,firstMiss));
        }

        void ShowAnswer(int index)
        {
            reviewIndex = Mathf.Clamp(index,0,questions.Count-1);
            var q = questions[reviewIndex];
            reviewPosition.text = $"Answer review   ·   {reviewIndex+1} / {questions.Count}";
            reviewPrompt.text = string.IsNullOrEmpty(q.Instruction) ? q.Prompt : $"{q.Instruction}\n{q.Prompt}";
            bool correct = q.SelectedLane == q.CorrectLane;
            reviewChoice.color = correct ? Mint : new Color(1,.76f,.52f);
            reviewChoice.text = q.AutoAnswered ? $"Autoplay chose {q.Answer}" :
                !q.SelectedLane.HasValue ? $"Missed   ·   Correct answer {q.Answer}" :
                correct ? $"Correct   ·   You chose {q.Answer}" :
                $"You chose {q.Choices[q.SelectedLane.Value]}   ·   Correct answer {q.Answer}";
            reviewSolution.text = q.Solution;
            previousAnswer.interactable = reviewIndex > 0;
            nextAnswer.interactable = reviewIndex+1 < questions.Count;
        }

        void CloseAnswerReview()
        {
            answerReview.SetActive(false);
            resultSummary.SetActive(true);
        }

        void UpdatePresentation()
        {
            float now = Time.unscaledTime;
            float blend = reducedMotion ? 1 : 1-Mathf.Exp(-Time.unscaledDeltaTime*14);
            if (levelList.activeInHierarchy)
            {
                float age = now-levelListOpenedAt;
                levelHeading.alpha = Entrance(age,.24f);
                AnimateLanes(menuNotes,now);
                for (int i=0;i<levelCards.Count;i++)
                {
                    var card = levelCards[i];
                    var rect = (RectTransform)card.Button.transform;
                    float entrance = Entrance(age-i*.045f,.32f);
                    float focused = IsFocused(card.Button) ? 1 : 0;
                    card.Focus = Mathf.Lerp(card.Focus,focused,blend);
                    card.Group.alpha = entrance * (card.Button.interactable ? 1 : .65f);
                    rect.anchoredPosition = reducedMotion ? Vector2.zero :
                        Vector2.up*(-28*(1-entrance)+card.Focus*6);
                    rect.localScale = Vector3.one*(reducedMotion ? 1 : 1+.018f*card.Focus);
                    card.Accent.color = Alpha(card.Accent.color,.60f+.40f*card.Focus);
                }
            }
            if (setupPanel.activeInHierarchy)
            {
                float entrance = Entrance(now-setupOpenedAt,.27f);
                ((RectTransform)setupMotion.transform).anchoredPosition = Vector2.right*(1-entrance)*26;
                setupMotion.alpha = entrance;
                AnimateSetupChoices(blend);
                var play = setupPlay.transform;
                float scale = !reducedMotion && IsFocused(setupPlay) ? 1.035f : 1;
                play.localScale = Vector3.Lerp(play.localScale,Vector3.one*scale,blend);
            }
            if (finished) resultsGroup.alpha = Entrance(now-resultsOpenedAt,.34f);
            if (loadingGroup.gameObject.activeSelf)
            {
                loadingProgress.fillAmount = Mathf.MoveTowards(loadingProgress.fillAmount,loadingTarget,
                    (reducedMotion ? 100 : 3.6f)*Time.unscaledDeltaTime);
                AnimateLanes(loadingNotes,now-loadingOpenedAt);
                if (fadingLoading)
                {
                    loadingGroup.alpha = 1-Entrance(now-loadingFadeAt,.22f);
                    if (loadingGroup.alpha <= 0) CancelLoading();
                }
            }
        }

        void AnimateSetupChoices(float blend)
        {
            int difficulty = (int)songRhythm[setupLevel-1];
            bool rotates = songOrbital[setupLevel-1];
            TintChoice(standardButton,!rotates,RhythmSelection,blend);
            TintChoice(orbitalButton,rotates,RhythmSelection,blend);
            for (int i=0;i<rhythmButtons.Length;i++) TintChoice(rhythmButtons[i],i==difficulty,RhythmSelection,blend);
            for (int i=0;i<subjectButtons.Length;i++) TintChoice(subjectButtons[i],i==(int)subject,SelectedColor,blend);
        }

        static void TintChoice(Button button, bool selected, Color active, float blend)
        {
            button.image.color = Color.Lerp(button.image.color,selected ? active : InactiveColor,blend);
        }

        float Entrance(float age, float duration) =>
            reducedMotion ? 1 : 1-Mathf.Pow(1-Mathf.Clamp01(age/duration),3);

        void AnimateLanes(RectTransform[] drops, float now)
        {
            float height = ((RectTransform)drops[0].parent).rect.height;
            for (int i=0;i<drops.Length;i++)
            {
                float beat = reducedMotion ? .22f + i*.18f : Mathf.Repeat(now*.66f+i*.19f,1);
                drops[i].anchoredPosition = Vector2.up*(.35f-.70f*beat)*height;
            }
        }

        static bool IsFocused(Button button) => button.interactable &&
            (EventSystem.current?.currentSelectedGameObject==button.gameObject ||
             RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform,Input.mousePosition));
    }
}
