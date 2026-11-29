# AR Molecule Builder

Đề tài 26101 · Môn Augmented Reality 20261 · Nhóm: Phạm Tiến Đạt, Nguyễn Văn Mạnh, Nguyễn Đình La Phát

Học sinh lớp 10 ghép thẻ nguyên tử in trên giấy; camera nhận thẻ (Unity + Vuforia), app kiểm tra luật liên kết
và hiện mô hình 3D, công thức Lewis, σ/π, phân cực, hiệu ứng electron. Ba chế độ: **Khám phá**, **Ghép thẻ**, **Nhiệm vụ**.

## Chạy nhanh (Unity)

1. Mở thư mục này bằng Unity 6 (6000.0.38f1 trở lên).
2. Thêm gói Vuforia (không kèm trong repo vì nặng 132 MB): giải nén `com.ptc.vuforia.engine-11.4.4.tgz`
   vào `C:\UnityPackages\com.ptc.vuforia.engine` (manifest trỏ tới đường dẫn này). Gói phải nằm ở đường dẫn
   chỉ có chữ không dấu: Vuforia không nạp được `UnityDriver.dll` khi đường dẫn có tiếng Việt.
3. **MoleculeAR ▸ Setup Project** (tạo font, prefab, scene, cấu hình).
4. Mở `Assets/_Project/Scenes/Menu.unity`, bấm Play. Chưa có Vuforia license key thì app dùng thẻ mô phỏng:
   kéo thẻ từ khay lên bàn bằng chuột, **Q/E** xoay, **H** che thẻ. Có key (lưu vào `vuforia_license.txt`) thì
   Play dùng webcam để quét thẻ in.

## Nội dung

| Hạng mục | Số lượng | Nằm ở |
|---|---:|---|
| Phân tử và ion nhiều nguyên tử (MO) | 15 | `Resources/Data/molecules.json` |
| Hợp chất ion (IF), ion (IO), tinh thể NaCl (CR) | 4 + 4 + 1 | `Resources/Data/ionic.json` |
| Cặp liên kết hydrogen (HB) | 4 | `Resources/Data/hbonds.json` |
| Nhiệm vụ ghép thẻ, câu trắc nghiệm, bài | 12, 10, 4 | `Resources/Data/quiz.json` |
| Chất ghép được từ thẻ | 18 | 14 phân tử + 4 hợp chất ion |
| Thẻ marker | 21 | `cards/` (PDF in), `Resources/Cards` |
| Prefab dựng tay | 8 | `Assets/_Project/Prefabs` (sinh bằng Setup Project) |

## Kiến trúc

```text
Vuforia ImageTarget / CardSimulator
  → AtomCard / MoleculeCard          Scripts/AR
  → CardRegistry                     giữ vị trí 0,3 s khi mất thẻ
  → ProximityGraph                   Scripts/Core: hai ngưỡng 8,5/10,5 cm, ưu tiên cạnh trung tâm, BFS
  → AssemblyLock                     ghép dần vượt giới hạn 5 thẻ
  → MoleculeValidator                6 bước mục 8.3
  → ResultStabilizer                 chống nhấp nháy 0,5 s
  → GameModeManager                  Scripts/Game: Khám phá, Ghép, Nhiệm vụ
      ├→ MoleculeRenderer / BondAnimator / HBondView / CrystalBuilder   Scripts/View
      ├→ FeedbackUI / InfoPanel
      └→ QuizManager → ProgressStore, ResultLogger
```

`Scripts/Core` là C# thuần (không UnityEngine), test được cả trong Unity Test Runner lẫn `dotnet test`.

## Kiểm thử

- `Tests/EditMode`: 38 ca luật phụ lục C, đồ thị khoảng cách, dữ liệu Hóa (octet, σ, π, cặp riêng, Δχ, góc liên kết),
  ghép dần C₂H₄, chống nhấp nháy, xoay thẻ, chấm nhiệm vụ.
- **MoleculeAR ▸ Kiểm tra dữ liệu molecules.json** chạy `DataChecker` trên dữ liệu thật.

## Thẻ in

Thẻ in sẵn ở `cards/`: `AR_Molecule_Cards_21.pdf` (in cả bộ 21 thẻ), `markers/` (ảnh marker gốc), `print/` (ảnh in 7 × 7 cm).

## Giấy phép tài nguyên

Font Noto Sans: SIL Open Font License 1.1. Màu nguyên tố theo bảng CPK của Jmol.
