using System.Linq;
using MoleculeAR;
using MoleculeAR.Core;
using MoleculeAR.Game;
using UnityEditor;
using UnityEngine;

/// <summary>
/// MoleculeAR ▸ Thử hoạt động AR: liệt kê 22 mục dùng thẻ AR của bài 10–12, bấm một mục là bắt đầu hoạt động đó
/// trên bàn mô phỏng (đang Play scene ARMain), bên dưới hiện trạng thái chấm. Dùng khi chưa có màn bài học.
/// </summary>
public sealed class LessonStageTester : EditorWindow
{
    Vector2 _scroll;
    LessonItem _current;
    int _completedCount;
    ILessonStage _hooked;

    [MenuItem("MoleculeAR/Thử hoạt động AR")]
    static void Open() => GetWindow<LessonStageTester>("Thử hoạt động AR");

    void OnInspectorUpdate() => Repaint();

    void OnGUI()
    {
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Bấm Play ở scene Menu hoặc ARMain, vào màn AR, rồi chọn một hoạt động bên dưới.", MessageType.Info);
            return;
        }
        var gm = Object.FindAnyObjectByType<GameModeManager>();
        if (gm == null || gm.Stage == null)
        {
            EditorGUILayout.HelpBox("Chưa ở scene ARMain (Menu → Ghép thẻ để vào).", MessageType.Warning);
            return;
        }
        Hook(gm.Stage);

        var items = GameData.Lessons.Nodes.SelectMany(n => n.Items.Select(i => (Node: n, Item: i))).Where(x => x.Item.UsesAr).ToList();
        EditorGUILayout.LabelField($"{items.Count} mục dùng thẻ AR", EditorStyles.boldLabel);
        _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.Height(Mathf.Max(120, position.height - 260)));
        foreach (var (node, item) in items)
        {
            string what = item.Activity == ActivityKind.Shells || item.Activity == ActivityKind.Lose || item.Activity == ActivityKind.Gain
                ? string.Join(", ", item.Elements.Select(Elements.Symbol))
                : string.Join(", ", item.Targets);
            string label = $"{node.Id} · {item.Kind}/{item.Activity} {what}";
            var style = item == _current ? EditorStyles.boldLabel : EditorStyles.label;
            if (GUILayout.Button(label, style))
            {
                if (gm.Mode != AppSession.Mode.Lesson) gm.SetMode(AppSession.Mode.Lesson);
                _current = item;
                _completedCount = 0;
                gm.Stage.Begin(item);
            }
        }
        EditorGUILayout.EndScrollView();

        if (GUILayout.Button("Kết thúc (End)")) { gm.Stage.End(); _current = null; }

        var s = gm.Stage.Status;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Đề", _current != null ? (_current.Hint ?? _current.Text) : "—", EditorStyles.wordWrappedLabel);
        EditorGUILayout.LabelField("Trạng thái", $"{s.State} · bước {s.Step}/{s.StepCount} · lỗi {s.Errors} · xong {s.Completed} (Completed phát {_completedCount} lần)");
        EditorGUILayout.LabelField("Khung dưới", $"{s.Title}: {s.Message}", EditorStyles.wordWrappedLabel);
        EditorGUILayout.LabelField("Chất / thẻ", $"{s.MoleculeId ?? "—"} / {(s.Element != null ? Elements.Symbol(s.Element.Value) : "—")}");
        EditorGUILayout.LabelField("Nút", $"Nhường/nhận e {s.CanTransfer} · Mở tinh thể {s.CanOpenCrystal} · tinh thể mở {s.CrystalOpen}, đặc {s.CrystalSolid}");
        using (new EditorGUILayout.HorizontalScope())
        {
            GUI.enabled = s.CanTransfer;
            if (GUILayout.Button("Nhường / nhận e")) gm.Stage.TransferElectron();
            GUI.enabled = s.CanOpenCrystal || s.CrystalOpen;
            if (GUILayout.Button(s.CrystalOpen ? "Đóng tinh thể" : "Mở tinh thể")) gm.Stage.OpenCrystal(!s.CrystalOpen);
            GUI.enabled = s.CrystalOpen;
            if (GUILayout.Button(s.CrystalSolid ? "Mô hình rỗng" : "Mô hình đặc")) gm.Stage.SetCrystalSolid(!s.CrystalSolid);
            GUI.enabled = true;
        }
    }

    void Hook(ILessonStage stage)
    {
        if (_hooked == stage) return;
        _hooked = stage;
        stage.Completed += () => _completedCount++;
    }
}
