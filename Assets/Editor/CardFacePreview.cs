using System.IO;
using System.Linq;
using MoleculeAR;
using MoleculeAR.Core;
using MoleculeAR.View;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Chụp ảnh xem trước mặt thẻ ảo (CardFace) và mô hình trên thẻ, không cần iPhone:
/// dựng cảnh mặt bàn + thẻ in (ảnh trong cards/aruco/cards) + mặt thẻ ảo + mô hình, rồi render ra PNG.
/// Chạy: Unity -batchmode -quit -projectPath . -executeMethod CardFacePreview.Run (không dùng -nographics)
/// Biến môi trường PREVIEW_OUT: đường dẫn file PNG (mặc định Logs/card_preview.png).
/// </summary>
public static class CardFacePreview
{
    const float Gap = 0.004f;

    [MenuItem("MoleculeAR/Chụp xem trước mặt thẻ ảo")]
    public static void Run()
    {
        string outPath = System.Environment.GetEnvironmentVariable("PREVIEW_OUT");
        if (string.IsNullOrEmpty(outPath)) outPath = "Logs/card_preview.png";
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Mặt bàn gỗ sáng như video.
        var table = GameObject.CreatePrimitive(PrimitiveType.Quad);
        table.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        table.transform.localScale = Vector3.one * 3f;
        table.transform.position = new Vector3(0f, -0.0005f, 0f);
        var tr = table.GetComponent<MeshRenderer>();
        tr.sharedMaterial = MaterialLibrary.Unlit;
        MaterialLibrary.SetColor(tr, new Color(0.80f, 0.77f, 0.72f));

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);

        float step = CardCatalog.FaceSizeMeters + Gap;
        // Hàng sau: thẻ đứng riêng, có nguyên tử nổi. Na đặt xoay ngang, Cl đặt ngược: chữ phải tự quay về phía người nhìn.
        string[] singles = { "H-A", "Na-A", "Cl-A", "M-NH3-A" };
        float[] yaw = { 0f, 90f, 180f, 0f };
        for (int i = 0; i < singles.Length; i++)
            Single(singles[i], new Vector3((i - 1.5f) * (step + 0.03f), 0f, 0.11f), yaw[i]);

        // Hàng trước: H–O–H đã ghép thành nước: thẻ thành phần xám, thẻ ghép ở giữa.
        string[] group = { "H-B", "O-A", "H-C" };
        for (int i = 0; i < group.Length; i++)
        {
            var card = Printed(group[i], new Vector3((i - 1f) * step, 0f, -0.02f));
            var face = CardFace.CreateForCard(card, group[i]);
            face.SetDimmed(true);
        }
        var db = GameData.Db;
        var water = db.Molecule(db.MoleculeIdForCard("M-H2O-A"));
        var root = new GameObject("Group H2O").transform;
        const float back = MoleculeRenderer.ModelBack;
        root.position = new Vector3(0f, MoleculeRenderer.HoverHeight, -0.02f + back);
        var renderer = root.gameObject.AddComponent<MoleculeRenderer>();
        renderer.ShowMolecule(water);
        var merged = CardFace.CreateMerged(root);
        merged.transform.localPosition += new Vector3(0f, -MoleculeRenderer.HoverHeight, -back);
        var mc = CardFace.MoleculeContent(water, "H₂O", "Phân tử", CardFace.MoleculeColor);
        merged.SetContent(mc.Number, mc.Mass, mc.Big, mc.Name, mc.Foot, mc.Band);
        merged.SetModelShadow(0.09f, new Vector2(0f, back));
        SetGlow(merged, 0.6f);

        // Một thẻ chưa nhận ra (chỉ thấy marker in), để so sánh.
        Printed("C-A", new Vector3(2.2f * step, 0f, -0.02f));

        foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)) t.ForceMeshUpdate(true, true);

        Shoot(new Vector3(0f, 0.36f, -0.36f), new Vector3(0f, 0f, 0.02f), 50f, 1800, 1100, outPath);
        Shoot(new Vector3(0.0f, 0.2f, -0.17f), new Vector3(0f, 0f, -0.01f), 50f, 1600, 1100, Path.ChangeExtension(outPath, null) + "_close.png");
        Debug.Log("[Preview] Đã ghi " + outPath);
    }

    static Transform Printed(string id, Vector3 pos)
    {
        var card = new GameObject(id).transform;
        card.position = pos;
        var paper = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(paper.GetComponent<Collider>());
        paper.transform.SetParent(card, false);
        paper.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        paper.transform.localScale = Vector3.one * CardCatalog.CardSizeMeters;
        var r = paper.GetComponent<MeshRenderer>();
        r.sharedMaterial = MaterialLibrary.Unlit;
        string png = Path.Combine("cards/aruco/cards", id + ".png");
        if (File.Exists(png))
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(png));
            var mpb = new MaterialPropertyBlock();
            mpb.SetTexture("_BaseMap", tex);
            mpb.SetColor("_BaseColor", Color.white);
            r.SetPropertyBlock(mpb);
        }
        return card;
    }

    static void Single(string id, Vector3 pos, float yaw)
    {
        var card = Printed(id, pos);
        card.rotation = Quaternion.Euler(0f, yaw, 0f);
        var face = CardFace.CreateForCard(card, id);
        var model = new GameObject("Model").transform;
        model.SetParent(card, false);
        var spot = new Vector3(0f, 0.03f, MoleculeRenderer.ModelBack);
        model.localPosition = spot;
        var mr = model.gameObject.AddComponent<MoleculeRenderer>();
        float footprint;
        if (Elements.TryParseCardId(id, out var e))
        {
            mr.ShowAtom(e);
            footprint = Elements.Info(e).DisplayRadius * 2f * MoleculeRenderer.MoleculeScale * 1.25f;
        }
        else
        {
            var db = GameData.Db;
            mr.ShowMolecule(db.Molecule(db.MoleculeIdForCard(id)));
            footprint = 0.075f;
        }
        face.SetModelShadow(footprint, new Vector2(spot.x, spot.z));
    }

    static void SetGlow(CardFace face, float alpha)
    {
        var glow = face.transform.Find("Turn/Glow").GetComponent<MeshRenderer>();
        var c = CardHighlight.ColorFor(ValidationState.Valid);
        c.a = alpha;
        MaterialLibrary.SetColor(glow, c);
    }

    static void Shoot(Vector3 eye, Vector3 target, float fov, int w, int h, string path)
    {
        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.transform.position = eye;
        cam.transform.LookAt(target);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 20f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.3f, 0.3f, 0.32f);
        cam.tag = "MainCamera";
        // Chạy bước chọn hướng chữ của từng thẻ như khi Play, rồi đặt mô hình theo hướng đó.
        var turn = typeof(CardFace).GetMethod("UpdateTurn", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        foreach (var f in Object.FindObjectsByType<CardFace>(FindObjectsSortMode.None))
        {
            turn.Invoke(f, new object[] { true });
            var model = f.transform.parent.Find("Model");
            if (model != null) model.localPosition = f.Turn * new Vector3(0f, 0.03f, MoleculeRenderer.ModelBack);
        }
        // Nhãn nguyên tử luôn quay về camera (Billboard chỉ chạy khi Play).
        foreach (var b in Object.FindObjectsByType<Billboard>(FindObjectsSortMode.None))
            b.transform.rotation = Quaternion.LookRotation(b.transform.position - cam.transform.position, Vector3.up);
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.DestroyImmediate(cam.gameObject);
        rt.Release();
    }
}
