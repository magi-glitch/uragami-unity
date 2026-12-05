using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Uragami
{
    // 色と材質。光の当たり方で色が変わらない「Unlit」で塗る（紙に描いた絵に見せるため）。
    // 色は企画書の 5 色（紙=白・壁=グレー・線=黒・敵=緑・画鋲=赤）に寄せる。
    public static class Paint
    {
        public static readonly Color PaperBg = new Color(0.965f, 0.955f, 0.925f);
        public static readonly Color Ground = new Color(0.30f, 0.30f, 0.31f);
        public static readonly Color Ink = new Color(0.08f, 0.08f, 0.09f);
        public static readonly Color Pin = new Color(0.86f, 0.16f, 0.16f);
        public static readonly Color Enemy = new Color(0.20f, 0.55f, 0.28f);

        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Shader unlit;

        public static Material Get(Color c, bool transparent = false)
        {
            string key = ColorUtility.ToHtmlStringRGBA(c) + (transparent ? "t" : "o");
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(unlit);
            m.SetColor("_BaseColor", c);
            if (transparent)
            {
                // URP の Unlit を半透明にする設定
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            cache[key] = m;
            return m;
        }

        // 箱（シミュレーションの座標）を画面に出す立方体を作る。
        // Unity のカメラは +z を向くので、手前（部屋の側）が + の HTML 版の z は符号を反転して置く。
        public static GameObject MakeBox(Box b, Color c, Transform parent, string name, bool transparent = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());   // 物理エンジンの当たりは使わない
            go.transform.SetParent(parent, false);
            Place(go.transform, b);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Get(c, transparent);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        public static void Place(Transform t, Box b)
        {
            t.localPosition = ToWorld(b.CenterX, b.CenterY, b.CenterZ);
            t.localScale = new Vector3(b.w, b.h, b.d);
        }

        public static Vector3 ToWorld(float x, float y, float z) => new Vector3(x, y, -z);
    }
}
