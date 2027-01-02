# Màu là luật chơi – kỹ thuật dự kiến (bản sơ bộ)

Ghi lại các kỹ thuật **có thể** dùng nếu nhóm đồng ý đề xuất. Chưa có code nào được viết. Mọi con số là giá trị khởi điểm, sẽ chỉnh sau bản thử.

## 1. Luật cần hỗ trợ

Dùng năng lực của viên đá tạo một vòng màu tạm quanh nhân vật. Vật câu đố trong vòng đổi trạng thái, hết màu thì đổi lại.

| Viên đá | Trong vòng màu | Khi màu phai |
| --- | --- | --- |
| Đỏ | Băng mặt hồ tan, vật kẹt trong băng trôi đi; bệ hạt bị cháy | Nước đông lại, vật kẹt ở vị trí mới |
| Vàng | Bệ ánh sáng hiện ra và đứng được | Bệ biến mất |
| Xanh lá | Hạt mọc thành bệ như hiện nay | Bệ vẫn đứng, chỉ mất khi bị lửa đốt |

## 2. Những gì đã có

| Phần | Ở đâu | Dùng được gì |
| --- | --- | --- |
| Vòng màu quanh nhân vật | PR #48: `AbilityColorPulse`, `ColorRestoreController.PlayAbilityPulse` | Hình ảnh: bán kính 7 ô, kéo dài khoảng 1,9 giây. Chưa báo gì cho vật trong vòng |
| Vật cản mở vĩnh viễn | `AbilityObstacle` | Giữ nguyên, không dùng cho vật câu đố vì nó ghi vào file lưu |
| Bệ hạt | `SeedPlantSpot`, `GrownSeedPlatform` | Khi bệ bị hủy, ô đất tự trống để gieo lại |
| Rơi về điểm an toàn | `FallToSafePoint` | Dùng cho lúc rơi xuống nước |
| Nạp phòng theo scene | `RoomManager` | Rời phòng rồi quay lại thì vật câu đố tự về vị trí đầu |

## 3. Kỹ thuật dự kiến

### 3.1 Vòng màu có tác dụng thật

- Tách phần tính tuổi, tâm, bán kính của vòng màu thành một lớp C# thuần. Shader và gameplay cùng đọc lớp này, nên vòng nhìn thấy luôn trùng vùng có tác dụng.
- Vật câu đố cài interface `IColorReactive`, gồm hai lời gọi: `OnColored(StoneType)` và `OnFaded(StoneType)`.
- Vật tự đăng ký vào một danh sách khi bật và gỡ ra khi tắt. Mỗi `FixedUpdate`, bộ điều khiển so khoảng cách từ vật tới tâm vòng.
- So với vùng lưu sẵn của vật, không hỏi collider, vì collider có thể đang tắt lúc băng đã tan.
- Nhiều vòng chồng nhau thì vật chỉ phai khi vòng cuối cùng hết.

### 3.2 Hồ băng và khúc gỗ

- Chia mặt hồ thành các đoạn nhỏ, mỗi đoạn là một vật câu đố. Nhờ vậy chỗ đứng khi dùng rìu lửa có ý nghĩa.
- Đoạn tan: tắt collider mặt băng, đổi sprite. Đoạn đông: bật lại.
- Khúc gỗ dùng `Rigidbody2D` Kinematic, trôi theo đường định sẵn với tốc độ cố định khi đoạn bên dưới đã tan. Kết quả lần nào cũng như nhau, dễ cân bằng.
- Phương án khác là `BuoyancyEffector2D` cho gỗ nổi tự do. Chưa chọn vì vật lý tự do khó đoán và dễ gây kẹt màn.
- Rơi xuống nước thì `FallToSafePoint` đưa về bờ. Hiện nó trừ 1 máu, cần thử xem có quá nặng cho phòng dạy luật không.

### 3.3 Bệ ánh sáng

- Bật tắt collider và sprite theo vòng vàng. Nhân vật đang đứng mà bệ tắt thì rơi bình thường.
- Khi chưa có màu, bệ vẫn để lại dấu mờ bằng hình dạng để người chơi đoán được vị trí.

### 3.4 Bệ hạt cháy được

- Thêm phản ứng với vòng đỏ cho `GrownSeedPlatform`: cháy ngắn rồi tự hủy.
- Cần thử kỹ: vòng đỏ lấy tâm ở nhân vật, nên đứng trên bệ hạt mà dùng rìu lửa sẽ đốt luôn bệ dưới chân. Nếu khó chịu thì chỉ đốt bệ nằm trong tầm chém.

### 3.5 Hình ảnh và dấu hiệu

- Shader của PR #48 chỉ cho hiện sắc độ cùng màu viên đá. Nước màu xanh trong vòng đỏ vì thế vẫn xám. Cần thêm ngoại lệ cho vật câu đố hoặc vẽ chúng ở lớp không qua bộ lọc.
- Mỗi trạng thái khác nhau ở hình dạng, không chỉ ở màu (NFR-12).
- Vật sắp đổi lại thì nhấp nháy viền 1 giây, kèm âm thanh.

## 4. Thông số

Đặt trong ScriptableObject, không hardcode (NFR-14).

| Thông số | Khởi điểm | Ghi chú |
| --- | --- | --- |
| Bán kính vòng màu | 4 ô | PR #48 đang dùng chung 7 ô cho cả ba đá, cần tách theo từng đá |
| Thời gian giữ màu | 4 giây | Rìu lửa hồi 1,5 giây nên có thể nối vòng mới trước khi phai |
| Thời gian phai | 1,2 giây | Giữ như PR #48 |
| Báo sắp phai | 1 giây | Tính vào cuối thời gian giữ màu |

Cờ `temporaryStoneColor` của PR #48 đang điều khiển cả vùng nhận đá lẫn vòng năng lực. Cần tách thành hai cờ để vùng nhận đá giữ màu vĩnh viễn theo FR-NAR-02.

## 5. Lưu game

Không thêm trường nào vào file lưu. Vật câu đố chỉ sống trong phòng đang nạp. Vách băng và mạng nhện vẫn lưu qua `opened_obstacles` như cũ.

## 6. Kiểm tra

- **EditMode test:** tuổi và bán kính vòng màu, hai vòng chồng nhau, vật ở mép vòng, tách hai cờ hồi màu.
- **Chơi tay trong sandbox:** nước đông lại khi nhân vật ở trong, gỗ ở hai đầu đường trôi, chết và hồi sinh giữa câu đố, tạm dừng lúc màu đang phai.
- **Softlock:** từ mọi vị trí của gỗ đều phải rời được phòng mà không cần giải đố (NFR-06).
- **Hiệu năng:** đo FPS khi có nhiều vòng và nhiều đoạn băng cùng lúc, yêu cầu ≥ 60 (NFR-01).

## 7. Chưa chốt

- Rơi xuống nước có trừ máu không?
- Vòng đỏ đốt mọi bệ hạt trong bán kính hay chỉ trong tầm chém?
- Cho vật câu đố đi qua bộ lọc màu bằng cách nào: sửa shader hay tách lớp vẽ?
