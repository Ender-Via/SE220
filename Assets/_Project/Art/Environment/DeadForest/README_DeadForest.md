# Rừng chết khu 1 (bổ sung T016) – hướng dẫn cho LVL

Dùng cho **R1-04 Rừng chết**, rải vài cây ở **R1-02 Bìa rừng** và **R1-03 Bãi săn** để rừng chết dần khi đi sang phải.

**Ô đất dùng lại `PAL_WinterForest`**, bộ này chỉ có vật trang trí và nền.

Pixel art PPU 32, Filter Point, không nén, Tilemap **Grid Cell Size 0,5**. Palette: `Palettes/PAL_DeadForest`. Không có collider.

## Vật trang trí (`Props/`)

Neo ở mép dưới ô, đặt trên mặt đất. Vật rộng nhiều ô: tô vào **ô trái**.

| Sprite | Cỡ (px) |
|---|---|
| `Tree_XS`, `Tree_S`, `Tree_M`, `Tree_L`, `Tree_XL` | 32×64, 48×80, 64×96, 64×112, 96×128 |
| `Tree_Snapped` (gãy đôi), `Tree_Hollow` (thân rỗng) | 64×80, 32×64 |
| `Stump_S/M/L` | 16×16, 24×16, 32×24 |
| `FallenTrunk_S/L` | 64×24, 96×32 |
| `ThornBush_S/M/L` | 16×16, 32×24, 48×32 |
| `Branch_S/M/L` | 16×8, 24×8, 32×16 |

- `ThornBush` chỉ để trang trí, **không gây sát thương**. Không đặt sát bẫy gai thật.
- `FallenTrunk` trông như bệ đứng được. Muốn cho đứng thì đặt collider ở Tilemap Ground, không thì để lùi sau mặt đất.

## Cây chặt được (FR-CMB-07, P2)

Chưa có code, cần GAME xác nhận có làm không. Sprite dùng cho GameObject nên **không có trong palette**, pivot ở giữa mép dưới:

- `ChopTree_0` → `ChopTree_1` → `ChopTree_2` → `ChopTree_3_Stump`: cùng khung 48×96, chỉ cần đổi sprite sau mỗi nhát chém.
- `ChopTree_FelledTrunk` (96×24): thân cây đổ, hiện cùng lúc với gốc cụt.

Nếu không làm, vẫn dùng được làm cây và gốc trang trí.

## Nền (`Backgrounds/`)

`BG_DeadForest_Mid` (640×360 px = 20×11,25 ô): mép trái và phải nối liền, lặp ngang được, phần trời trong suốt.

Thứ tự từ sau ra trước ở R1-04:

1. `BG_Cliff_Far_SourceTree` (bộ vách đá): gần như đứng yên theo camera.
2. `BG_DeadForest_Mid`: trôi chậm hơn tiền cảnh.
3. Vật trang trí và mặt đất.

R1-04 cần thấy bóng cây cội nguồn. Hai lớp nền cùng tông, nên dời `BG_DeadForest_Mid` sao cho cây cội nguồn nằm ở **khoảng trống giữa hai thân lớn**.

## Nguồn

Art do ARTE tạo bằng ChatGPT, nhóm sở hữu, không cần ghi công. Ô đất khu 1 vẫn là bộ của Kauzz, xem `Docs/CREDITS.md` mục 2.
