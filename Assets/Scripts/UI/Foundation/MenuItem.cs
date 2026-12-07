using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FFF7.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public class MenuItem : UIInteractable
    {
        [Header("动画参数")]
        [SerializeField] float hoverTransition = 0.1f;
        [SerializeField] float normalAlpha = 0.41f;
        [SerializeField] float hoverAlpha = 1f;

        [Header("图标")]
        [SerializeField] Image iconNormal;
        [SerializeField] Image iconHovered;

        [Header("文字")]
        [SerializeField] TMP_Text label;
        [SerializeField] Material HoverMat;
        [SerializeField] Material normalMat;
        [SerializeField] Vector2 hoverOffset;

        public float Height => ((RectTransform)transform).anchoredPosition.y;

        public event Action<MenuItem> ItemHovered;
        public event Action<MenuItem> Picked;

        private RectTransform _labelRT;
        private Vector2 _labelBasePos;

        protected void Awake()
        {
            _labelRT = label.rectTransform;
            _labelBasePos = _labelRT.anchoredPosition;

            Hover(false, false);
        }

        protected override void OnHover(bool on) { if (on) ItemHovered?.Invoke(this); }
        protected override void OnClicked() => Picked?.Invoke(this);

        public void Hover(bool on, bool animate)
        {
            Vector2 pos = on ? _labelBasePos + hoverOffset : _labelBasePos;
            float aText = on ? hoverAlpha : normalAlpha;
            float aNormal = on ? 0f : normalAlpha;
            float aHover = on ? hoverAlpha : 0f;

            _labelRT.DOKill(); label.DOKill(); iconNormal.DOKill(); iconHovered.DOKill();

            if (!animate) {
                _labelRT.anchoredPosition = pos;
                label.SetAlpha(aText);
                iconNormal.SetAlpha(aNormal);
                iconHovered.SetAlpha(aHover); 
            }
            else
            {
                _labelRT.DOAnchorPos(pos, hoverTransition).SetEase(Ease.OutCubic);
                label.DOFade(aText, hoverTransition);
                iconNormal.DOFade(aNormal, hoverTransition);
                iconHovered.DOFade(aHover, hoverTransition);
            }

            label.fontSharedMaterial = on ? HoverMat : normalMat;
        }

        public void ResetState() => Hover(false, false);
    }
}
