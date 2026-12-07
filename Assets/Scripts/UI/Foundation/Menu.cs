using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace FFF7.UI
{
    public class Menu : MonoBehaviour
    {
        [SerializeField] List<MenuItem> items;
        [SerializeField] Image highlight;

        [Header("入场")]
        [SerializeField] float itemFadeIn = 0.3f;
        [SerializeField] float firstDelay = 0.22f;
        [SerializeField] float stagger = 0.08f;
        [SerializeField] Vector2 introOffset = new Vector2(-30, 0);

        [Header("离场")]
        [SerializeField] float itemFadeOut = 0.66f;
        [SerializeField] float finalDelay = 0.3f;
        [SerializeField] Vector2 outroOffset = new Vector2(30, 0);

        [Header("高光")]
        [SerializeField] Vector2 highlightOffset = new Vector2(220.5f, 0);
        [SerializeField] float hlAlpha = 0.8f;
        [SerializeField] float hlAlphaMin = 0.6f;
        [SerializeField] float hlFadeIn = 0.3f;
        [SerializeField] float hlSlide = 0.1f;
        [SerializeField] float hlBreath = 1.4f;

        public int Count => items.Count;
        public int Index { get; private set; }
        public bool Interactive { get; private set; }

        /// <summary>从插入时刻起，到"高光开始亮"的时长。Controller 用它对齐 version。</summary>
        public float HighlightAt => firstDelay + stagger * (items.Count - 1) + itemFadeIn;

        public event Action<int> Picked;
        public event Action<int> IntroFinished;
        public event Action<int> OutroFinished;

        private Sequence _seq;
        private CanvasGroup[] _group;
        private RectTransform[] _rect;
        private Vector2[] _basePos;

        void Awake()
        {
            _group ??= new CanvasGroup[Count];
            _rect ??= new RectTransform[Count];
            _basePos ??= new Vector2[Count];

            for (int i = 0; i < Count; i++)
            {
                if (items[i] == null) continue;
                _group[i] = items[i].GetComponent<CanvasGroup>();
                _rect[i] = items[i].GetComponent<RectTransform>();
                _basePos[i] = _rect[i].anchoredPosition;
                items[i].Hovered += OnItemHovered;
                items[i].Picked += OnItemPicked;
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < Count; i++)
            {
                if (items[i] == null) continue;
                items[i].Hovered -= OnItemHovered;
                items[i].Picked -= OnItemPicked;
            }
        }

        void Start()
        {
            ResetState();
        }

        void OnItemHovered(MenuItem item)
        {
            if (!Interactive) return;
            Index = items.IndexOf(item);

            for (int k = 0; k < Count; k++)
                items[k].Hover(items[k] == item, true);

            if (highlight != null)
            {
                highlight.DOKill();
                highlight.rectTransform.DOKill();
                highlight.rectTransform.DOAnchorPosY(item.Height, hlSlide)
                            .SetEase(Ease.OutCubic)
                            .OnComplete(() => StartBreath())
                            .SetLink(gameObject);
            }
        }

        void OnItemPicked(MenuItem item)
        {
            if (!Interactive) return;
            Index = items.IndexOf(item);

            Picked?.Invoke(Index);
            PlayOutro(Index);
        }

        public void PlayIntro(Action onHighlightReady = null)
        {
            _seq?.Kill();
            Interactive = false;
            ResetState();

            _seq = DOTween.Sequence();
            for (int i = 0; i < Count; i++)
            {
                float at = firstDelay + i * stagger;
                _seq.Insert(at, _group[i].DOFade(1f, itemFadeIn));
                _seq.Insert(at, _rect[i].DOAnchorPos(_basePos[i], itemFadeIn));
            }

            float hlAt = firstDelay + stagger * (Count - 1) + itemFadeIn;
            _seq.Insert(hlAt, highlight.DOFade(hlAlpha, hlFadeIn));
            _seq.InsertCallback(hlAt, () =>
            {
                for (int k = 0; k < Count; k++) items[k].Hover(k == 0, true);   // 不动高光
                Index = 0;
                onHighlightReady?.Invoke();
            });
            _seq.InsertCallback(hlAt + hlFadeIn, StartBreath);

            _seq.OnComplete(() => { Interactive = true; IntroFinished?.Invoke(Index); });
            _seq.SetLink(gameObject);
        }

        public void PlayOutro(int except)
        {
            _seq?.Kill();
            Interactive = false;

            _seq = DOTween.Sequence();
            for (int i = 0; i < Count; i++)
            {
                if (i == except) continue;
                _seq.Insert(0f, _group[i].DOFade(0f, itemFadeOut));
                _seq.Insert(0f, _rect[i].DOAnchorPos(_basePos[i] + introOffset, itemFadeOut));
            }
            _seq.Insert(0f, highlight.DOFade(1f, itemFadeOut * 0.5f));
            _seq.Insert(itemFadeOut * 0.5f, highlight.DOFade(hlAlpha, itemFadeOut * 0.5f));
            _seq.Insert(itemFadeOut, highlight.DOFade(0f, finalDelay));
            _seq.Insert(itemFadeOut, _group[except].DOFade(0f, finalDelay));
            _seq.Insert(itemFadeOut, _rect[except].DOAnchorPos(_basePos[except] + outroOffset, finalDelay));

            _seq.OnComplete(() => { ResetState(); OutroFinished?.Invoke(except); });
            _seq.SetLink(gameObject);
        }

        void StartBreath()
        {
            if (highlight == null) return;
            highlight.DOKill();
            highlight.SetAlpha(hlAlpha);
            highlight.DOFade(hlAlphaMin, hlBreath)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine)
                .SetLink(gameObject);
        }

        public void ResetState() {
            if (highlight != null)
            {
                highlight.DOKill();
                highlight.SetAlpha(0);
                highlight.rectTransform.DOKill();
                highlight.rectTransform.anchoredPosition = _basePos[0] + highlightOffset;
            }

            _seq?.Kill();
            for (int i = 0; i < Count; i++)
            {
                if (_group[i] != null) _group[i].SetAlpha(0);
                if (_rect[i] != null && _basePos[i] != null) _rect[i].anchoredPosition = _basePos[i] + introOffset;
                items[i].ResetState();
            }
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.A)) PlayIntro();
            if (Input.GetKeyDown(KeyCode.S)) PlayOutro(0);
        }
    }
}