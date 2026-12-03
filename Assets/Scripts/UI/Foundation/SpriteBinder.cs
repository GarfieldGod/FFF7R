using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class SpriteBinder
{
    readonly Image _image;
    int _token;

    public SpriteBinder(Image image) => _image = image;

    public Sprite Current { get; private set; }
    public bool IsReady => Current != null;

    public void Set(string key, Action<Sprite> onDone = null)
    {
        int t = ++_token;
        Current = null;

        if (_image == null) return;

        if (string.IsNullOrEmpty(key))       // 清空
        {
            _image.sprite = null;
            _image.enabled = false;
            onDone?.Invoke(null);
            return;
        }

        _image.enabled = false;              // 旧图先撤

        GameAssets.Sprites.Request(key, s =>
        {
            if (t != _token) return;         // 已经有更新的请求，丢弃
            if (_image == null) return;      // 宿主已销毁

            if (s == null) { onDone?.Invoke(null); return; }   // 加载失败

            _image.sprite = s;
            _image.enabled = true;
            Current = s;
            onDone?.Invoke(s);
        });
    }

    public void Clear(Action<Sprite> onDone = null) => Set(null, onDone);
}