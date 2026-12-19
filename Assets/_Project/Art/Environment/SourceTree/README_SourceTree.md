# Tileset cây cội nguồn (T045) – hướng dẫn cho LVL

Dùng cho **R3-03 Vách rễ**, **R3-04 Chân cây**, **R3-05 Ngọn cây**. Đá dựng và đá xếp chồng hợp với **R3-02 Vườn đá**.

Pixel art cùng quy ước với các bộ trước (CLAUDE.md mục 5): ô **16×16 px**, **PPU 32**, Filter **Point**, không nén. Tilemap **Grid Cell Size 0,5**.

Palette: `Palettes/PAL_SourceTree` (Window > 2D > Tile Palette).

Tile art **không có collider**. Collider vẫn là Tilemap gray-box layer **Ground**. Vẽ art trên Tilemap riêng.

## Cách vẽ nhanh: Rule Tile

Chọn **`TILE_SourceTree_Auto`** (ô đầu tiên, góc trên bên trái palette) và tô theo hình khối gray-box. Unity tự chọn mặt tuyết, vách, góc ngoài, góc trong, trần, bệ mỏng 1 ô và cột 1 ô. Ruột khối được đổi ngẫu nhiên cho đỡ lặp.

Nên dùng 3 Tilemap chồng nhau:

1. **Nền khối:** chỉ tô `TILE_SourceTree_Auto`.
2. **Vá:** ô đặt tay để che chỗ cần sửa, Order in Layer cao hơn 1.
3. **Trang trí:** dốc, rễ, phiến đá, vật trang trí, Order in Layer cao nhất.

### Dốc 45°

Rule Tile không biết dốc là đất, nên ô cạnh dốc vẫn vẽ mép. Cách làm:

- Đặt `Slope45_UpRight` / `Slope45_UpLeft` ở Tilemap Trang trí.
- Ở Tilemap Vá, tô `Fill_01..09` vào các ô **ngay dưới** dốc và dưới phần đất cao, để che dải tuyết.
- Ở Tilemap Vá, tô `Top_01..06` vào ô đất cao **sát đỉnh dốc**, để che mép vách.

## Ô đặt tay

| Sprite | Dùng cho |
|---|---|
| `Top`, `Bottom`, `Left`, `Right` (01–06), `Corner_*` (01–02), `Fill` (01–09) | Các mảnh của khối, khi cần đặt tay |
| `Strip_L/M1..3/R` | Bệ mỏng 1 ô |
| `Column_T/M1..3/B` | Cột rộng 1 ô |
| `SeedSoil_01`, `SeedSoil_02` | **Ô đất gieo hạt**, rộng 2 ô (1 unit); tô vào ô trái, đè lên mặt đất. Nên dùng thống nhất **`SeedSoil_01`** (mầm hai lá) |

Sprite `*_In_*` là góc trong, Rule Tile tự dùng, không có trong palette.

## Vật trang trí (`Props/`)

Vật rộng nhiều ô: tô vào **ô trái**.

**Neo ở mép dưới ô** (đặt trên sàn):
- `Altar_Clean`, `Altar_Frozen`: phiến đá 48×48 px. Hai bản trùng khung hình nên đổi qua lại không bị giật.
- `StandingStone_01/02`, `Cairn_S/L`: đá dựng, đá xếp chồng.
- `Root_Horizontal_01/02`, `Root_Arch_01/02`, `Root_Vertical_01/02`: rễ lớn, đặt đè lên nền khối cho đỡ đơn điệu. **Chỉ để trang trí**, không đặt ở chỗ dễ bị nhầm là bệ.
- `BarkChunk_S/M/L`, `Stump_S/L`: mảnh vỏ, gốc rễ.
- `Bedroll`: túi ngủ cũ, dấu vết nhóm phiêu lưu.

**Treo dưới trần** (tô vào ô **ngay dưới** trần, gốc rễ tự nối lên trần):
- `HangingRoot_S/M/L`.
- `DryVine_01/02`: trông giống vật cản đốt được, **không đặt chắn lối đi** nếu không đốt được.

## Phiến đá – cho SYS (T042)

Ba hốc **để trống**, thứ tự từ trái sang: **lửa (đỏ), kim cương (vàng), lá (xanh)**. Mỗi hốc rộng **7×7 px**. Tâm hốc so với pivot của sprite (unit, PPU 32):

| Hốc | x | y |
|---|---|---|
| Đỏ | 0,203 | 0,453 |
| Vàng | 0,516 | 0,453 |
| Xanh lá | 0,828 | 0,453 |

Gray-box phiến đá trong `EndingTools.cs` rộng 3 unit, các viên đá to 0,5 unit và nằm trên mặt phiến. Phiến đá thật chỉ rộng **1,5 unit**, nên khi thay art cần dời 3 viên đá vào tâm hốc ở bảng trên và thu còn khoảng **0,22 unit**.

## Nền (`Backgrounds/`, 640×360 px = 20×11,25 ô)

| Ảnh | Phòng | Cách dùng |
|---|---|---|
| `BG_SourceTree_TreeBase` | R3-03, R3-04 | Gốc cây khổng lồ. **Một phần ba dưới trong suốt**: hạ ảnh xuống cho mép dưới của hình khuất sau mặt đất, nếu không sẽ lộ dải trống |
| `BG_SourceTree_Canopy` | R3-05 | Cành cây trên biển mây, phủ kín khung |

Mép trái và phải của hai ảnh nối liền, nhưng **nên tránh lặp** trong một phòng vì sẽ thấy nhiều thân cây giống hệt nhau. Cho nền trôi thật chậm theo camera.

## Lưu ý

- Màu giữ nguyên bản gốc, chưa ép bảng màu chung.
- Chưa có bản cây đã hồi sinh cho ending.
- Nguồn: art do ARTE tạo bằng ChatGPT, nhóm sở hữu, không cần ghi công.
