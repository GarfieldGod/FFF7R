using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using FFF7.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [SerializeField] float fadeInTime = 0.66f;
    [SerializeField] float fadeOutTime = 0.66f;

    [Header("Logo")]
    [SerializeField] TMP_Text logo;
    [SerializeField] float logoYOffset = 10f;

    [Header("Version")]
    [SerializeField] TMP_Text versionText;

    [Header("菜单")]
    [SerializeField] Menu menu;

    private RectTransform logoRect;
    private float logoYStart;

    public event Action<int> OnFadeOutFinished;

    void Awake()
    {
        logoRect = logo.GetComponent<RectTransform>();
        logoYStart = logoRect.anchoredPosition.y;

        menu.Picked += OnOutroStart;
        menu.OutroFinished += OnOutroFinished;
    }

    void OnDestroy()
    {
        menu.Picked -= OnOutroStart;
        menu.OutroFinished -= OnOutroFinished;
    }

    void Start() => ReadyForIntro();

    public void AnimeIn()
    {
        ReadyForIntro();
        logoRect?.DOKill(); logo?.DOKill(); versionText?.DOKill();

        // 开始动画
        logoRect.DOAnchorPosY(logoYStart, fadeInTime).SetLink(gameObject);
        logo.DOFade(1f, fadeInTime).SetLink(gameObject);

        menu.PlayIntro(() =>
        {
            versionText.DOFade(1f, fadeInTime).SetLink(gameObject);
        });
    }

    void AnimeOut()
    {
        logoRect?.DOKill(); logo?.DOKill(); versionText?.DOKill();

        logoRect.DOAnchorPosY(logoYStart - logoYOffset, fadeOutTime).SetLink(gameObject);
        logo.DOFade(0f, fadeOutTime).SetLink(gameObject);
        versionText.DOFade(0f, fadeOutTime).SetLink(gameObject);
    }

    void OnOutroStart(int index) => AnimeOut();

    void OnOutroFinished(int index) => OnFadeOutFinished?.Invoke(index);

    void ReadyForIntro()
    {
        logoRect.anchoredPosition = new Vector2(logoRect.anchoredPosition.x, logoYStart - logoYOffset);
        logo.alpha = 0f;

        versionText.DOKill();
        versionText.alpha = 0f;
    }
}