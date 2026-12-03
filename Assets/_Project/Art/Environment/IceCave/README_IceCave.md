# Tileset hầm băng (khu 2): hai phương án cho LVL chọn

ARTE (T032) chuẩn bị hai bộ tileset cho hầm băng, **chọn một bộ** để phủ lên gray-box khu 2 (T049). Bộ không được chọn sẽ xóa khỏi project trước khi phát hành.

Cả hai bộ đều là tranh vẽ tay, **không phải pixel art**, nên dùng Filter **Bilinear**. Vì vậy chúng lệch phong cách với tileset khu 1 (Winter Forest, pixel 16 px) cho tới khi nhóm chốt lại cách hiển thị (PPU, Pixel Perfect Camera).

| | **A – Gemini** | **B – LudicArts** |
|---|---|---|
| Palette | `OptionA_Gemini/Palettes/PAL_IceCave_A_Gemini` | `OptionB_LudicArts/Palettes/PAL_IceCave_B_LudicArts` |
| Nguồn | Tạo bằng AI (Gemini), ARTE cắt | Free Ice Forest Platformer Tileset, LudicArts.com (CC BY 4.0) |
| Kiểu | Khối băng, trần có cột băng, gai, tinh thể | Đất đá băng có lớp tuyết phía trên, nhiều dốc |
| Có trần hang | **Có** (cột băng treo, mép trần) | **Không** (mặt nào cũng phủ tuyết) |
| Nền | 3 cảnh hang (`Backgrounds/`), độ phân giải thấp | 1 cảnh núi tuyết ngoài trời, mờ |
| Kích thước | 1 ô = 128 px (PPU 128), vật trang trí PPU 120 | 1 ô = 256 px (PPU 256) |
| Số tile | 36 tile + 34 vật trang trí | 56 tile + 7 vật trang trí |

## Cách dùng

1. Mở **Window > 2D > Tile Palette**, chọn palette của phương án muốn thử.
2. Trong scene phòng, tạo thêm một Tilemap **riêng cho art** (ví dụ `Geometry/Art_IceCave`), cùng Grid với gray-box (Cell Size 1). Collider vẫn để ở Tilemap gray-box layer **Ground**: các tile art **không có collider**.
3. **Mỗi tile chiếm 1 ô**, khớp lưới gray-box.
4. **Mảnh lớn hơn 1 ô** được neo vào **góc dưới trái** của ô được tô, nên chúng chiếm thêm các ô bên phải hoặc phía trên:
   - Dốc của A: rộng 2 ô.
   - Cột băng `Pillar` của A: cao 3 ô.
   - Cây của B: cao 3 ô.
5. **Vật trang trí (bộ A):**
   - Cột băng và dải cột băng: neo ở **mép trên** của ô, dùng để treo dưới trần.
   - Gai, tinh thể, khối băng, đống tuyết: neo ở **mép dưới**, đặt trên sàn.
   - Đá và bệ lơ lửng: neo ở giữa ô.
   - Nếu cần đặt lệch khỏi lưới, kéo sprite thẳng vào scene thay vì tô bằng palette.
6. **Nền:** kéo sprite trong `Backgrounds/` (A) hoặc `Assets/ThirdParty/IceForest_LudicArts/Background.png` (B) vào scene. Đặt Sorting Order thấp và cho chạy parallax chậm. Ở PPU hiện tại, mỗi nền rộng khoảng 19–20 ô.

## Bố cục palette A

- **3 hàng trên cùng:** khối 5×3. Hàng trên cùng có tuyết và mép, cột trái và phải là mép bên. Ô trắng là tuyết, ô xám là đá. Bên phải là dải cột băng và `Pillar`.
- **Hàng tiếp theo:** góc dốc trái, ô giữa, góc dốc phải, mép cột băng trái và phải.
- **Hàng tiếp theo:** mặt dưới trần có cột băng treo.
- **Hàng tiếp theo:** bệ băng bo tròn (đầu trái, 3 ô giữa, đầu phải).
- **Hàng tiếp theo:** 4 dốc 2 ô.
- **Phần còn lại:** vật trang trí.

`SPR_IceA_IceBlock_Meltable` là khối băng dành cho vật cản **cần rìu lửa làm tan**.

## Đã bỏ khỏi cả hai bộ

Rương, chìa khóa, cửa, đồng xu, kim cương, trái cây, thùng gỗ, cây thông Noel. Lý do: game không có vật phẩm, tiền tệ hay cửa khóa (SRS mục 4).

Cũng đã bỏ rêu và cây san hô phát sáng xanh lá, vì **xanh lá là màu của viên đá sự sống** (khu 3).

## Lưu ý

- Bộ A có vài **tinh thể màu xanh ngọc ngả lục**: `Crystal_03`, `Crystal_04`, `Crystal_Glow`. Nếu nhóm thấy dễ nhầm với đá xanh lá thì bỏ ba tinh thể này.
- Bộ B có **cây và bụi có lá xanh** dưới tuyết, hợp với ngoài trời hơn là trong hang.
- Nguồn và giấy phép của cả hai bộ ghi trong `Docs/CREDITS.md`. Bộ B **bắt buộc ghi công** LudicArts.com.
