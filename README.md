# AR Molecule Builder

Đề tài 26101 · Môn Augmented Reality 20261 · Nhóm: Phạm Tiến Đạt, Nguyễn Văn Mạnh, Nguyễn Đình La Phát

Học sinh lớp 10 ghép thẻ nguyên tử in trên giấy; camera nhận thẻ (Unity + Vuforia), app kiểm tra luật liên kết
và hiện mô hình 3D, công thức Lewis, σ/π, phân cực, hiệu ứng electron. Ba chế độ: **Khám phá**, **Ghép thẻ**, **Nhiệm vụ**.

## Chạy nhanh (Unity)

1. Mở thư mục này bằng Unity 6 (6000.0.38f1 trở lên).
2. Thêm gói Vuforia (không kèm trong repo vì nặng 132 MB): chép file `com.ptc.vuforia.engine-11.4.4.tgz` vào thư mục
   `Packages/` của dự án, **không giải nén, không đổi tên**. Làm trước khi mở Unity. Manifest trỏ tới file này bằng
   đường dẫn tương đối nên Windows và Mac dùng chung; git bỏ qua file `.tgz`.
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

## Phân công công việc

Mỗi người phụ trách số mảng ngang nhau và nhận khoảng 3 việc mỗi tuần. Báo cáo tuần viết luân phiên:
tuần 3 Đạt, tuần 4 Phát, tuần 5 Mạnh, tuần 6 Đạt.

### Vai trò

| Thành viên | Vai trò chính |
|---|---|
| Phạm Tiến Đạt – 20231573 | Dữ liệu hóa học, logic chế độ học, thử nghiệm người dùng |
| Nguyễn Văn Mạnh – 20231609 | Thẻ in, ghép thẻ theo khoảng cách, đo đạc, bản Android, UX/UI |
| Nguyễn Đình La Phát – 20231619 | Nhận thẻ và hiển thị AR, bản iPhone, hiệu năng |

### Toàn bộ dự án

| Mảng việc | Phụ trách | Hiện trạng |
|---|---|---|
| Dữ liệu hóa học: phân tử, ion, liên kết hydrogen | Đạt | Xong |
| Bộ kiểm tra phân tử, logic chế độ học (Lộ trình, Ôn tập, câu hỏi tại chỗ) | Đạt | Xong, cần thử với người học |
| Cỡ mô hình và mô hình hợp chất ion, tinh thể | Đạt | Đang sửa |
| Thử nghiệm người dùng, đánh giá hiệu quả học tập | Đạt (cả nhóm hỗ trợ) | Chưa làm |
| Báo cáo cuối kỳ | Đạt | Chưa làm |
| Thẻ in ArUco, ghép thẻ theo khoảng cách | Mạnh | Xong, cần đo lại ngưỡng |
| Đo đạc kỹ thuật: tỉ lệ theo dõi, sai số khoảng cách | Mạnh | Chưa làm |
| Bản Android (bộ dò ArUco cho Android) | Mạnh | Chưa làm |
| UX/UI các màn hình và khung phản hồi | Mạnh | Đang sửa |
| Slide bảo vệ | Mạnh | Chưa làm |
| Bộ dò ArUco và pose 6-DoF trên iPhone | Phát | Xong, cần bám mượt hơn |
| Hiển thị AR: mặt thẻ ảo, thẻ ghép | Phát | Xong |
| Bản iOS, hiệu năng và nhiệt | Phát | Cần đo |
| Video demo | Phát | Chưa làm |

### Sửa lỗi ưu tiên (từ 11/12)

| Thành viên | Việc | File chính | Xong khi |
|---|---|---|---|
| Phát | Thẻ ảo bám marker mượt hơn: dự đoán theo chuyển động máy, khóa thẻ khi nằm yên, giảm rung khi bị che một phần | `AR/ArucoCardTracker.cs`, `AR/CameraFrameHub.cs`, `Plugins/iOS/ArucoCore.h` | Video di máy chậm và nhanh quanh 3 thẻ: không rung, không trễ thấy rõ |
| Đạt | Mô hình nhỏ lại cho gọn trong mặt thẻ 7 cm, hạ độ cao nổi (`MoleculeScale`, `HoverHeight`) | `View/MoleculeRenderer.cs` | Mọi chất nằm gọn trong thẻ, không che chữ |
| Đạt | Tối ưu mô hình hợp chất ion và tinh thể NaCl: bố cục gọn, nhãn dễ đọc, ít đối tượng hơn | `View/MoleculeRenderer.cs` (`ShowIonic`), `View/CrystalBuilder.cs`, `Game/GroupPresenter.cs` | Ảnh từng hợp chất rõ ràng, tinh thể mở không giật |
| Mạnh | Chỉnh UX/UI: trang chủ, Lộ trình, Ôn tập, Kết quả, khung phản hồi, bảng thông tin; thống nhất cỡ chữ, khoảng cách, màu | `Game/MenuController.cs`, `View/UIFactory.cs`, `View/FeedbackUI.cs`, `View/InfoPanel.cs` | Danh sách lỗi UX đã sửa, có ảnh trước và sau |

Mặt thẻ ảo (`View/CardFace.cs`) do Phát giữ; cần đổi chữ hay màu trên thẻ thì gửi Phát. Đổi cỡ mô hình thì báo Phát
vì vị trí mô hình nằm trong `CardDecor.cs` và `GroupPresenter.cs`. Mỗi người làm trên nhánh riêng; người khác thử
trên máy mình trước khi gộp vào `main` (Phát thử phần Mạnh, Mạnh thử phần Đạt, Đạt thử phần Phát).

### Theo tuần

**Tuần 3 (19/11–27/11), đã xong**

| Thành viên | Việc |
|---|---|
| Đạt | Nhập dữ liệu phân tử, hợp chất ion, liên kết hydrogen; bộ kiểm tra phân tử 6 bước; vẽ mô hình từ JSON; gộp code lên GitHub; báo cáo tuần 3 |
| Mạnh | Sinh và in 21 thẻ; Vuforia theo dõi 5 ảnh cùng lúc; script thẻ; đồ thị khoảng cách hai ngưỡng |
| Phát | Menu, màn hình AR, ba chế độ học, bàn mô phỏng; build iOS, sửa lỗi cấu hình Vuforia |

**Tuần 4 (28/11–04/12), đã xong**

| Thành viên | Việc |
|---|---|
| Đạt | Bỏ bản web và bàn mô phỏng; camera AR cấu hình trong code; mô hình đẹp và mượt hơn; câu hỏi tại chỗ và kiểm thử; sửa logic Nhiệm vụ, Lộ trình, Kết quả |
| Mạnh | Thiết kế và sinh 21 thẻ ArUco; công cụ đánh giá bộ dò so với OpenCV; chạy thử trên Android |
| Phát | Bộ dò ArUco và pose 6-DoF; mặt thẻ ảo, thẻ ghép, công cụ xem trước; thử trên iPhone, sửa 3 lỗi hiển thị; báo cáo tuần 4 |

**Tuần 5 (05/12–11/12): đo đạc và ổn định trên thẻ in thật**

| Thành viên | Việc | Kết quả cần nộp |
|---|---|---|
| Đạt | Thống nhất đường dẫn gói Vuforia cho Windows và Mac, cập nhật README | Clone về là build được trên mọi máy |
| Đạt | Chạy lại kiểm thử EditMode, thêm kiểm thử cho Ôn tập | Tất cả kiểm thử đạt |
| Đạt | Rà nội dung hóa học trên mặt thẻ ảo (tên, khối lượng, hình dạng, cấu hình electron) của 21 thẻ và các chất ghép | Bảng đối chiếu, sửa chỗ sai |
| Mạnh | In bộ thẻ ArUco đúng 100%, đo tỉ lệ theo dõi 5 thẻ ở 30–40 cm | Bảng tỉ lệ theo dõi từng thẻ |
| Mạnh | Đo khoảng cách giữa các thẻ so với thước, chỉnh ngưỡng ghép cho thẻ 6,6 cm | Sai số dưới 1 cm, ngưỡng mới |
| Mạnh | Viết báo cáo tuần 5 | Báo cáo Việt và Anh |
| Phát | Quay lại video iPhone sau khi sửa lỗi hiển thị; ghép H₂O, NH₃, CH₄, NaCl | Video từng chất |
| Phát | Đo hiệu năng và nhiệt: tốc độ dò, khung hình, thời gian tới khi máy nóng | Bảng số liệu, giảm tải nếu cần |
| Phát | Thử 4 chế độ (Khám phá, Ghép thẻ, Lộ trình, Ôn tập) với thẻ ArUco | Danh sách lỗi cho cả nhóm |

**Tuần 6 (12/12–18/12): Android và thử nghiệm với người học**

| Thành viên | Việc | Kết quả cần nộp |
|---|---|---|
| Đạt | Soạn bài kiểm tra trước và sau khi dùng app (khoảng 10 câu) và phiếu khảo sát độ dễ dùng | Bộ câu hỏi, phiếu khảo sát |
| Đạt | Sửa lỗi logic và nội dung trong danh sách lỗi tuần 5 | Các lỗi đã đóng |
| Đạt | Viết báo cáo tuần 6 | Báo cáo Việt và Anh |
| Mạnh | Đưa bộ dò ArUco sang Android (dùng lại phần C++ của bản iOS) | App Android nhận được thẻ |
| Mạnh | Build APK, đo theo dõi trên Android và so với iPhone | Bảng so sánh hai nền tảng |
| Mạnh | Chuẩn bị bộ thẻ in và chỗ ngồi cho buổi thử | Đủ thẻ cho người thử |
| Phát | Sửa lỗi AR và hiển thị trong danh sách lỗi tuần 5 | Các lỗi đã đóng |
| Phát | Tổ chức buổi thử với ít nhất 5 bạn cùng lớp (cả nhóm tham gia) | Kịch bản thử, ghi chép, video |
| Phát | Quay video demo hoàn chỉnh, dài 2–3 phút | Video demo |

Việc đưa bộ dò sang Android của Mạnh ở tuần 6 là việc nặng nhất, nên việc thứ ba của Mạnh tuần đó là việc nhẹ.
Nếu Mạnh làm xong Android sớm thì nhận thêm phần tổng hợp số liệu buổi thử từ Đạt.

## Giấy phép tài nguyên

Font Noto Sans: SIL Open Font License 1.1. Màu nguyên tố theo bảng CPK của Jmol.
