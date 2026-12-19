# Lều tiều phu 4 trạng thái (T052, FR-NAR-03) – hướng dẫn cho LVL, SYS

Cùng một túp lều ở **R1-01**, đổi hình theo **số viên đá** đã có.

| Sprite | Số đá | Dấu hiệu |
|---|---|---|
| `SPR_Cabin_State0` | 0 | Tuyết dày, cửa sổ tối, ống khói bị tuyết bịt |
| `SPR_Cabin_State1` | 1 | Cửa sổ sáng, ống khói hở, tuyết tan quanh ống khói |
| `SPR_Cabin_State2` | 2 | Mái gần sạch tuyết, cửa đã sửa, có đèn lồng |
| `SPR_Cabin_State3` | 3 | Hết băng tuyết, có dây leo, hoa và cỏ |

Bốn bản khác nhau về **hình**, nên vẫn phân biệt được khi màn hình trắng đen (NFR-12).

Pixel art PPU 32, Filter Point, không nén. Khung ảnh 144×128 px, lều 128×112 px (4×3,5 ô), cửa cao khoảng 62 px.

## Đặt vào phòng – LVL

- Pivot ở **giữa mép dưới**: đặt vị trí Y bằng đúng mặt đất.
- Nằm sau nhân vật (Order in Layer thấp hơn), **không có collider**.
- Dùng vật liệu Sprite-Lit-Default như các hình khác.
- Cần khoảng đất phẳng rộng 4 ô.

## Đổi trạng thái – SYS

- Cả 4 sprite cùng khung và cùng pivot, chỉ cần thay `SpriteRenderer.sprite`, không phải dời vị trí.
- Chọn theo **số lượng** đá (`GameProgress.Instance.Data.stones.Count`, giới hạn 0–3), không theo loại đá.
- Cập nhật khi vào phòng và khi có `GameProgress.OnStoneAdded`.

## Điểm gắn hiệu ứng (so với pivot, đơn vị unit)

| Điểm | x | y | Trạng thái |
|---|---|---|---|
| Đèn cửa sổ | 0,64 | 1,48 | 1, 2, 3 |
| Đèn lồng | −0,06 | 1,56 | 2, 3 |
| Khói, miệng ống khói | 1,03 | 3,41 | 1, 2, 3 |

Khói và đèn chưa có trong bộ này. Khói là VFX, cần thống nhất với LEAD (T050).

## Nguồn

Art do ARTE tạo bằng ChatGPT, nhóm sở hữu, không cần ghi công.
