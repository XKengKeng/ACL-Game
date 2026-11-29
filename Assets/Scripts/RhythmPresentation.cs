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
        Text reviewPosition, reviewPrompt, reviewChoice, reviewSolution;
        Button previousAnswer, nextAnswer;
        int reviewIndex;
        RectTransform[] menuNotes, loadingNotes;
        Text loadingTitle, loadingDetails, loadingStatus;
        Image loadingProgress;
        Coroutine loadingRoutine;
        float levelListOpenedAt, setupOpenedAt, resultsOpenedAt, loadingOpenedAt;
        float loadingTarget, loadingFadeAt;
        bool fadingLoading;

        static readonly Color LoadingBackground = new Color(.019f, .028f, .067f);
        static readonly Color Mint = new Color(.29f, .94f, .82f);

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
            MakeText(heading.transform, "Choose a level", 27, TextAnchor.MiddleLeft, 0,.025f,.64f,.34f,HintColor);
            PanelImage(heading.transform, "Title accent", Mint, 0,0,.07f,.011f);
            menuNotes = BuildLaneMotif(heading.transform, .76f,.07f,.99f,.92f);
        }

        void LevelCard(Button button, string title, string description, Color color)
        {
            Transform parent = button.transform;
            var shade = PanelImage(parent,"Card glow",Alpha(color,.18f),.36f,0,1,1);
            shade.sprite = glow;
            var accent = PanelImage(parent,"Card accent",Alpha(color,.74f),0,0,.012f,1);
            PanelImage(parent,"Card lower edge",Alpha(color,.23f),.012f,0,1,.012f);
            MakeText(parent,title,36,TextAnchor.MiddleLeft,.065f,.43f,.83f,.86f,Color.white);
            var detail = MakeText(parent,description,21,TextAnchor.MiddleLeft,.065f,.15f,.83f,.46f,HintColor);
            detail.resizeTextForBestFit = true;
            detail.resizeTextMinSize = 16;
            detail.resizeTextMaxSize = 21;

            for (int lane = 0; lane < 4; lane++)
            {
                float x = .848f + lane * .031f;
                float height = .16f + ((lane + 2 * levelCards.Count) % 4) * .09f;
                PanelImage(parent,"Card lane",Alpha(color,.16f),x,.20f,x+.004f,.79f);
                PanelImage(parent,"Card note",Alpha(color,.69f),x-.006f,height+.14f,x+.011f,height+.18f);
            }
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
            PanelImage(card.transform,"Rank accent",Mint,0,.992f,1,1);
            resultText = MakeText(card.transform,"",42,TextAnchor.MiddleCenter,.06f,.43f,.94f,.93f,Color.white);
            resultButtons = new GameObject("Result Actions",typeof(RectTransform));
            resultButtons.transform.SetParent(card.transform,false);
            SetRect(resultButtons.GetComponent<RectTransform>(),0,0,1,1);
            MakeButton(resultButtons.transform,"Review answers",.12f,.27f,.88f,.41f,new Color(.09f,.31f,.32f),OpenAnswerReview);
            MakeButton(resultButtons.transform,"Retry",.12f,.08f,.48f,.22f,new Color(.10f,.3f,.4f),Restart);
            MakeButton(resultButtons.transform,"Level select",.52f,.08f,.88f,.22f,new Color(.2f,.16f,.35f),ShowMenu);
            var review = PanelImage(layer.transform,"Answer review",PanelColor,.20f,.17f,.80f,.79f);
            answerReview = review.gameObject;
            PanelImage(review.transform,"Review accent",Mint,0,.99f,1,1);
            reviewPosition = MakeText(review.transform,"",24,TextAnchor.MiddleLeft,.07f,.81f,.93f,.94f,Mint);
            reviewPrompt = MakeText(review.transform,"",36,TextAnchor.MiddleLeft,.07f,.58f,.93f,.82f,Color.white);
            reviewChoice = MakeText(review.transform,"",26,TextAnchor.MiddleLeft,.07f,.46f,.93f,.57f,Color.white);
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
                    card.Group.alpha = entrance;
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
            TintChoice(standardButton,!rotates,blend);
            TintChoice(orbitalButton,rotates,blend);
            for (int i=0;i<rhythmButtons.Length;i++) TintChoice(rhythmButtons[i],i==difficulty,blend);
            for (int i=0;i<subjectButtons.Length;i++) TintChoice(subjectButtons[i],i==(int)subject,blend);
        }

        static void TintChoice(Button button, bool selected, float blend)
        {
            button.image.color = Color.Lerp(button.image.color,selected ? SelectedColor : InactiveColor,blend);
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
