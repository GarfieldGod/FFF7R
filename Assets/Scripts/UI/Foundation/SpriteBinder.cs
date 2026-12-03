using UnityEngine.UI;

public sealed class SpriteBinder
{
    readonly Image _image;
    int _token;

    public SpriteBinder(Image image) => _image = image;

    public void Set(string key)
    {
        int t = ++_token;                    // 先占号
        if (_image == null) return;

        if (string.IsNullOrEmpty(key))       // 清空
        {
            _image.sprite = null;
            _image.enabled = false;
            return;
        }

        _image.enabled = false;              // 旧图先撤

        GameAssets.Sprites.Request(key, s =>
        {
            if (t != _token) return;         // 已经有更新的请求，丢弃
            if (_image == null) return;      // 宿主已销毁
            if (s == null) return;           // 加载失败，保持隐藏

            _image.sprite = s;
            _image.enabled = true;
        });
    }

    public void Clear() => Set(null);
}
