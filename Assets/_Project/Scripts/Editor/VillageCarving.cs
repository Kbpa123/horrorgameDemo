using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    // 以厘米指定每层截面，独立调整斜率与中心。木板保留切面，人物的球体共享顶点。
    readonly struct Slice
    {
        public readonly float Y, Width, Depth, X, Z, Slope, Twist;
        public Slice(float y, float width, float depth, float x = 0, float z = 0, float slope = 0, float twist = 0)
        {
            Y = y; Width = width; Depth = depth; X = x; Z = z; Slope = slope; Twist = twist;
        }

        public Vector3 Point(float angle)
        {
            float x = Mathf.Sin(angle + Twist);
            return new Vector3(X + Width * x, Y + x * Slope, Z - Depth * Mathf.Cos(angle + Twist));
        }
    }

    sealed class Carving
    {
        readonly List<Vector3> _points = new();
        readonly List<Color> _paint = new();
        readonly List<int> _indices = new();

        static Color Paint(int color)
        {
            var tint = new Color((color >> 16) / 255f, (color >> 8 & 255) / 255f, (color & 255) / 255f);
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? tint.linear : tint;
        }

        public void Face(int color, Vector3 a, Vector3 b, Vector3 c)
        {
            // 固定的两档颜料偏色，重建场景时每一片颜色都保持一致。
            var tint = Paint(color);
            if (_points.Count % 9 == 0) tint *= .89f;
            int index = _points.Count;
            _indices.Add(index); _indices.Add(index + 1); _indices.Add(index + 2);
            _points.Add(a * .01f); _points.Add(b * .01f); _points.Add(c * .01f);
            _paint.Add(tint); _paint.Add(tint); _paint.Add(tint);
        }

        public void Plate(int color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Face(color, a, b, c);
            Face(color, c, d, a);
        }

        public void Loft(int color, int sides, params Slice[] rings)
        {
            for (int i = 0; i < sides; i++)
            {
                float step = Mathf.PI * 2 / sides;
                float angle = i * step;
                var bottom = rings[0];
                var a = bottom.Point(angle);
                var b = bottom.Point(angle + step);
                Face(color, new(bottom.X, bottom.Y, bottom.Z), a, b);
                for (int j = 1; j < rings.Length; j++)
                {
                    var c = rings[j].Point(angle);
                    var d = rings[j].Point(angle + step);
                    if ((i + j) % 2 == 0) Plate(color, a, c, d, b);
                    else Plate(color, c, d, b, a);
                    a = c; b = d;
                }
                var top = rings[rings.Length - 1];
                Face(color, new(top.X, top.Y, top.Z), b, a);
            }
        }

        public void Lump(int color, float x, float y, float z, float w, float h, float depth, float tilt = 0, int n = 7)
        {
            Loft(color, n, new(y - h, w * .38f, depth * .41f, x, z, tilt * .25f, -.12f),
                 new(y, w, depth, x, z, tilt), new(y + h, w * .48f, depth * .54f, x, z, tilt * .5f, .23f));
        }

        // 像早期三维软件里的低分段球。只在球体内部共享法线，拼装件的接缝刻意留下。
        public void Ball(int color, Vector3 center, Vector3 radii, int sides = 8, int rows = 5, float roll = 0)
        {
            int south = _points.Count;
            var rotation = Quaternion.Euler(0, 0, roll);
            var tint = Paint(color);
            void Add(Vector3 unit)
            {
                _points.Add((center + rotation * Vector3.Scale(unit, radii)) * .01f);
                _paint.Add(tint);
            }
            void Triangle(int a, int b, int c)
            {
                _indices.Add(a); _indices.Add(b); _indices.Add(c);
            }
            Add(Vector3.down);
            for (int row = 1; row < rows; row++)
            {
                float height = Mathf.PI * row / rows;
                float radius = Mathf.Sin(height);
                for (int i = 0; i < sides; i++)
                {
                    float a = Mathf.PI * 2 * i / sides;
                    Add(new Vector3(radius * Mathf.Sin(a), -Mathf.Cos(height), -radius * Mathf.Cos(a)));
                }
            }
            int north = _points.Count;
            Add(Vector3.up);
            for (int i = 0; i < sides; i++)
            {
                int a = south + 1 + i;
                int b = south + 1 + (i + 1) % sides;
                Triangle(south, a, b);
                for (int row = 1; row < rows - 1; row++, a += sides, b += sides)
                {
                    Triangle(a, a + sides, b);
                    Triangle(a + sides, b + sides, b);
                }
                Triangle(north, b, a);
            }
        }

        public void Bake(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(_points);
            mesh.SetColors(_paint);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }
    }

    const string CarvedPath = "Assets/_Project/Materials/Garden/Carved.mat";
    Material _carvedPaint, _figurePaint;

    // 人物与树木、屋顶分材质。贴图作为子资源保存，重复生成时复用原有 GUID。
    Material FigurePaint()
    {
        if (_figurePaint) return _figurePaint;
        const string path = "Assets/_Project/Materials/Garden/Villagers.mat";
        _figurePaint = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!_figurePaint)
        {
            _figurePaint = new Material(Shader.Find("Horror/VillageFigure"));
            AssetDatabase.CreateAsset(_figurePaint, path);
        }
        const int size = 64;
        var grain = _figurePaint.GetTexture("_Grain") as Texture2D;
        if (!grain || !AssetDatabase.IsSubAsset(grain))
        {
            grain = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { name = "Dry pigment" };
            AssetDatabase.AddObjectToAsset(grain, _figurePaint);
        }
        var random = new System.Random(167);
        var colors = new Color32[size * size];
        for (int i = 0; i < colors.Length; i++)
        {
            byte level = (byte)random.Next(0, 256);
            colors[i] = new Color32(level, level, level, 255);
        }
        grain.filterMode = FilterMode.Point;
        grain.wrapMode = TextureWrapMode.Repeat;
        grain.SetPixels32(colors);
        grain.Apply(false, false);
        _figurePaint.SetTexture("_Grain", grain);
        EditorUtility.SetDirty(grain);
        EditorUtility.SetDirty(_figurePaint);
        return _figurePaint;
    }
    readonly Dictionary<string, Mesh> _parts = new();

    // 将网格作为共享材质的子资源烘焙。按部件名复用原对象，避免重复执行 Tools 生成额外资源。
    void Mount(Transform part, int role, Carving carving)
    {
        if (!_carvedPaint)
        {
            _carvedPaint = AssetDatabase.LoadAssetAtPath<Material>(CarvedPath);
            if (!_carvedPaint)
            {
                _carvedPaint = new Material(Shader.Find("Horror/Carved"));
                AssetDatabase.CreateAsset(_carvedPaint, CarvedPath);
            }
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(CarvedPath))
                if (asset is Mesh mesh) _parts[mesh.name] = mesh;
        }
        string name = role + "_" + part.name;
        if (!_parts.TryGetValue(name, out var baked))
        {
            baked = new Mesh { name = name };
            AssetDatabase.AddObjectToAsset(baked, _carvedPaint);
            _parts.Add(name, baked);
        }
        carving.Bake(baked);
        part.gameObject.AddComponent<MeshFilter>().sharedMesh = baked;
        part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = role < 8 || role == 50 || role == 51
            ? FigurePaint() : _carvedPaint;
    }
}
}
