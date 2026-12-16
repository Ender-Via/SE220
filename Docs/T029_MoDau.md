# T029 — Mở đầu: đốn củi và săn thú

**Phạm vi:** R1-01 (lều) → R1-02 (bìa rừng) → R1-03 (bãi săn), dẫn sang R1-04.  
**Thời lượng mục tiêu:** 2–4 phút.  
**Trạng thái:** Bản chữ và nhịp cảnh để bàn giao; chưa nối vào gameplay.

## Kịch bản

### 1. R1-01 — Lều tiều phu

Màn hình mở trên bếp lửa xám yếu ớt. Gió lùa qua vách lều; tiều phu đặt mẩu củi cuối cùng vào lửa. Không cần lời dẫn dài. Người chơi bắt đầu điều khiển và đi về phía bìa rừng.

- **Nội tâm hiện trên màn hình:** “Củi chỉ còn từng này. Lửa cũng chẳng đủ ấm.”
- **Mục tiêu ngắn:** “Tìm củi ở bìa rừng.”

### 2. R1-02 — Bìa rừng

Một thân cây chết nằm ngay trên đường đi, tạo cơ hội đầu tiên để người chơi dùng rìu. Sau khi thân cây bị chặt, chuyển mục tiêu sang bữa ăn.

- **Gợi ý tại thân cây:** “Dùng rìu chặt cây chết.”
- **Nội tâm sau khi chặt:** “Đủ củi cho tối nay. Giờ phải tìm thứ gì ăn được.”
- **Mục tiêu ngắn:** “Săn thú ở bãi săn.”

### 3. R1-03 — Bãi săn

Người chơi lần theo dấu thú trong tuyết. Hai con sói tuyết khiến cuộc săn không còn an toàn và tạo tình huống học né. Khi săn thành công, đoạn mở đầu kết thúc; người chơi có lý do đi sâu hơn vì vùng quanh lều đang cạn kiệt.

- **Nội tâm sau cuộc săn:** “Thú rừng cũng thưa dần. Nếu mai không tìm được gì ở gần lều, tôi phải đi sâu hơn.”
- **Mục tiêu tiếp theo:** “Đi sâu vào rừng.”

## Chữ cần đưa vào game

| Khóa đề xuất | Nội dung |
| --- | --- |
| `intro.hut.line` | Củi chỉ còn từng này. Lửa cũng chẳng đủ ấm. |
| `intro.hut.objective` | Tìm củi ở bìa rừng. |
| `intro.wood.prompt` | Dùng rìu chặt cây chết. |
| `intro.wood.line` | Đủ củi cho tối nay. Giờ phải tìm thứ gì ăn được. |
| `intro.hunt.objective` | Săn thú ở bãi săn. |
| `intro.hunt.line` | Thú rừng cũng thưa dần. Nếu mai không tìm được gì ở gần lều, tôi phải đi sâu hơn. |
| `intro.next.objective` | Đi sâu vào rừng. |

## Ghi chú triển khai

- Lời nội tâm ngắn, chỉ hiện khi tới mốc tương ứng; không dừng điều khiển bằng đoạn cắt cảnh dài.
- Phần mô tả hành động và âm thanh ở trên là ghi chú cho người dựng cảnh, không đưa nguyên văn lên UI.
- R1-02 và R1-03 hiện chưa có đối tượng cây chặt được, thú săn được hay hệ thống mục tiêu/thoại. Các câu trên đã có trong `Assets/_Project/Localization/vi.json`; nhóm gameplay cần tạo mốc tương tác và UI để gọi đúng khóa.
- Không cần buộc người chơi quay về lều sau cuộc săn; đường R1-03 → R1-04 tiếp tục luồng khám phá của GDD.

## Tích hợp R3-02

- Hai cửa nối R3-01 và R3-03 tạm tắt vì hai phòng chưa có trong Build Profiles. Bật lại khi đã nối và kiểm tra chuyển phòng.
- Tuyến chơi hiện chưa có cửa đi vào R3-02. Để kiểm tra mẩu giấy 3, mở scene nền `Sandbox_RoomTransition` và thêm `R3-02` (Open Additive) trước khi bấm Play.
- Checkpoint và đá xanh vẫn thuộc phần dựng phòng R3-02 theo SRS. T029 đặt mẩu giấy tại phòng này.
