using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Material dùng chung, đổi màu bằng MaterialPropertyBlock (mục 4.4).
    /// Ưu tiên material trong Resources/Materials (do MoleculeAR ▸ Setup Project tạo để chắc chắn shader được build);
    /// nếu thiếu thì tạo từ shader URP.
    /// </summary>
    public static class MaterialLibrary
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        public static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        static Material _opaque, _fade, _unlit, _card, _glow;

        public static Material Opaque => _opaque ? _opaque : (_opaque = Load("AtomOpaque", "Universal Render Pipeline/Lit", false));
        public static Material Fade => _fade ? _fade : (_fade = Load("AtomFade", "Universal Render Pipeline/Lit", true));
        public static Material Unlit => _unlit ? _unlit : (_unlit = Load("Unlit", "Universal Render Pipeline/Unlit", false));
        public static Material Glow => _glow ? _glow : (_glow = Load("ElectronGlow", "Universal Render Pipeline/Unlit", true));
        public static Material CardFace => _card ? _card : (_card = Load("CardFace", "Universal Render Pipeline/Unlit", false));

        static Material Load(string name, string shaderName, bool transparent)
        {
            var m = Resources.Load<Material>("Materials/" + name);
            if (m == null)
            {
                var shader = Shader.Find(shaderName) ?? Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
                m = new Material(shader) { name = name, enableInstancing = true };
                if (transparent) MakeTransparent(m);
            }
            Beautify(m, shaderName);
            return m;
        }

        /// <summary>Làm mặt cầu bóng, hơi ánh kim và bật phát sáng để mô hình nổi bật hơn (dùng cả material có sẵn lẫn tạo mới).</summary>
        public static void Beautify(Material m, string shaderName)
        {
            if (shaderName == null || !shaderName.Contains("Lit") || shaderName.Contains("Unlit")) return;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.72f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.12f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }

        /// <summary>Đặt material URP sang chế độ trong suốt (dùng cả trong Editor khi tạo asset).</summary>
        public static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        static MaterialPropertyBlock _mpb;

        public static void SetColor(Renderer r, Color c)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, c);
            // Phát sáng nhẹ theo màu nguyên tố để khối cầu sống động hơn, mờ dần theo alpha.
            _mpb.SetColor(EmissionId, new Color(c.r, c.g, c.b, 1f) * (0.22f * c.a));
            r.SetPropertyBlock(_mpb);
        }
    }
}
