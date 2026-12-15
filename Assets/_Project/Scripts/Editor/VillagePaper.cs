using UnityEditor;
using UnityEngine;
using Picture = HorrorGame.HorrorModules.VillageDay.Picture;

namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    Texture2D[] _drawings;

    // 直接引用每张纸的 PNG。美术覆盖同名文件后，Unity 会沿用已有引用。
    void LoadDrawings()
    {
        const string folder = "Assets/_Project/Textures/Village/Doodles/";
        _drawings = System.Array.ConvertAll(System.Enum.GetNames(typeof(Picture)), name =>
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + name + ".png");
            if (!texture) throw new System.InvalidOperationException("缺少序幕图画 " + name);
            return texture;
        });
        Refs("_drawings", _drawings);
    }

    void Paper(Transform parent, Picture icon, float x, float y, float z, float width, float roll = 0)
    {
        var paper = Sign(parent, 0, x, y, z, width);
        paper.name = icon.ToString();
        paper.texture = _drawings[(int)icon];
        paper.uvRect = new Rect(0, 0, 1, 1);
        paper.rectTransform.sizeDelta = new Vector2(100, 62.5f);
        paper.rectTransform.localRotation = Quaternion.Euler(0, 0, roll);
    }
}
}
