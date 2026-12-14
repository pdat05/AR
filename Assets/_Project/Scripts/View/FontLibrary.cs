using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Font giao diện: Nunito (Regular, Bold, Black) giống bản web, có dấu tiếng Việt và chỉ số dưới (₂ ₃ ₄).
    /// Ký tự Nunito không có (⁺ ⁻ σ π δ χ) lấy từ Noto Sans qua danh sách font dự phòng; mũi tên → và dấu ≡
    /// cả hai font đều thiếu nên lấy từ LiberationSans đi kèm TextMesh Pro. Các font đều theo giấy phép SIL Open Font License.
    /// </summary>
    public static class FontLibrary
    {
        static TMP_FontAsset _regular, _bold, _black, _notoRegular, _notoBold, _symbols;

        public static TMP_FontAsset Regular => _regular ? _regular : (_regular = Load("Nunito-Regular", NotoRegular));
        public static TMP_FontAsset Bold => _bold ? _bold : (_bold = Load("Nunito-Bold", NotoBold));
        public static TMP_FontAsset Black => _black ? _black : (_black = Load("Nunito-Black", NotoBold));

        static TMP_FontAsset NotoRegular => _notoRegular ? _notoRegular : (_notoRegular = Load("NotoSans-Regular", Symbols));
        static TMP_FontAsset NotoBold => _notoBold ? _notoBold : (_notoBold = Load("NotoSans-Bold", Symbols));

        /// <summary>LiberationSans tạo lúc chạy từ file .ttf của TextMesh Pro, để Unity không ghi thêm ký tự vào asset gốc.</summary>
        static TMP_FontAsset Symbols
        {
            get
            {
                if (_symbols) return _symbols;
                var source = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF - Fallback");
                if (source == null || source.sourceFontFile == null)
                {
                    Debug.LogWarning("Thiếu font LiberationSans của TextMesh Pro, ký tự → và ≡ sẽ không hiện");
                    return null;
                }
                _symbols = Create(source.sourceFontFile, "LiberationSans");
                return _symbols;
            }
        }

        static TMP_FontAsset Create(Font font, string name)
        {
            var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            asset.name = name + " SDF (runtime)";
            return asset;
        }

        public static TMP_FontAsset Get(Weight w) => w == Weight.Black ? Black : w == Weight.Bold ? Bold : Regular;

        static TMP_FontAsset Load(string name, TMP_FontAsset fallback)
        {
            var asset = Resources.Load<TMP_FontAsset>("Fonts/" + name + " SDF");
            if (asset == null)
            {
                var font = Resources.Load<Font>("Fonts/" + name);
                if (font == null)
                {
                    Debug.LogWarning("Thiếu font Resources/Fonts/" + name + ", dùng font mặc định của TMP");
                    return TMP_Settings.defaultFontAsset;
                }
                asset = Create(font, name);
            }
            if (fallback != null && fallback != asset)
            {
                if (asset.fallbackFontAssetTable == null) asset.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (!asset.fallbackFontAssetTable.Contains(fallback)) asset.fallbackFontAssetTable.Add(fallback);
            }
            return asset;
        }
    }
}
