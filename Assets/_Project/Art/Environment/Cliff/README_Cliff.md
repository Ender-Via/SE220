# Tileset vách đá (T038) – hướng dẫn cho LVL

Dùng cho **R2-06 Đấu trường vách đá**, **R2-07 Vách đá** và có thể cả **R3-01 Sườn núi**. Nền xa có bóng cây cội nguồn dùng được cho mọi phòng ngoài trời, kể cả R1-04.

Pixel art cùng quy ước với khu 1 và hầm băng (CLAUDE.md mục 5): ô **16×16 px**, **PPU 32**, Filter **Point**, không nén. Tilemap **Grid Cell Size 0,5**.

- **Palette:** `Palettes/PAL_Cliff` (Window > 2D > Tile Palette).
- **Ô nền:** `TS_Cliff_Terrain.png`, đã cắt thành 30 sprite `SPR_Cliff_*`. Tile ở `Tiles/TILE_Cliff_*`.
- **Vật trang trí:** `Props/` (21 sprite), đã có trong palette.
- **Nền:** `Backgrounds/`, mỗi ảnh 640×360 px = 20×11,25 ô.

Tile art **không có collider**. Collider vẫn là Tilemap gray-box layer **Ground**. Vẽ art trên một Tilemap riêng.

## Ô nền

| Sprite | Dùng cho |
|---|---|
| `Block_TL/T/TR`, `Block_L/R`, `Block_BL/B/BR` | Khối đá: mặt trên có tuyết, hai vách bám băng, mặt dưới có cột băng |
| `Fill_01`, `Fill_02`, `Fill_03` | Ruột khối. Đặt xen kẽ cho đỡ lặp; `Fill_03` có tảng đá lớn, chỉ chèn lác đác |
| `Arena_L`, `Arena_M1`, `Arena_M2`, `Arena_R` | Sàn phẳng cho đấu trường boss 1 (R2-06). Lặp `M1`/`M2` ở giữa |
| `Wall_FaceLeft`, `Wall_FaceRight` | Vách cao **3 ô** có gờ tuyết; mặt vách quay về phía có tên. Tô vào ô **dưới cùng** |
| `Edge_DropA`, `Edge_DropB` | Mép vực: sàn kết thúc ở bờ dốc đứng. Dùng ở mép khe dạy dash (R2-07) |
| `Ledge_FromWallL`, `Ledge_FromWallR` | Gờ hẹp nhô ra khỏi vách |
| `Overhang` | Mỏm đá nhô ra có cột băng, **rộng 2 ô**; tô vào ô trái, cột băng thòng xuống ô bên dưới |
| `InnerCorner_WallRight`, `InnerCorner_WallLeft` | Góc trong nơi sàn gặp vách |
| `CeilCorner_L`, `CeilCorner_R` | Góc trong của trần |
| `Slope45_UpRight`, `Slope45_UpLeft` | Dốc 45°, 1×1 ô |
| `Slope26_UpRight`, `Slope26_UpLeft` | Dốc thoải, **2 ô ngang**; tô vào ô trái |

## Vật trang trí

**Neo ở mép trên ô** (treo dưới gờ, trần):
- `IcicleLedge_S/M/L`: mỏm đá có cột băng.
- `ClimbRope`: dây leo núi cũ buộc vào đinh sắt, dấu vết nhóm phiêu lưu. Treo trên vách, **chỉ để trang trí**, không leo được.

**Neo ở giữa ô:** `Crack_01..04`, vết nứt để dán lên vách đá.

**Neo ở mép dưới ô** (đặt trên sàn):
- `Rock_S/M/L/XL`: tảng đá.
- `Rubble_S/M/L`: đá vụn.
- `SnowDrift_WallLeft/WallRight`: tuyết dồn sát vách. Mặt cắt thẳng phải **áp vào vách** ở phía có tên.
- `DeadShrub_S/M/L`: bụi cây khô.
- `DeadTree_CliffEdge`: cây khô bám mép vực, khoảng 2×2,3 ô.

## Nền (parallax)

| Ảnh | Vị trí | Cách dùng |
|---|---|---|
| `BG_Cliff_Far_SourceTree` | Sau cùng | Bầu trời, núi xa, **cây cội nguồn**. **Không lặp ngang** (lặp sẽ thấy 2 cây). Cho đi theo camera, gần như đứng yên |
| `BG_Cliff_Mid_Ridges` | Giữa | Dãy núi, nửa trên trong suốt. Mép trái và phải nối liền, **lặp ngang** được cho phòng rộng. Trôi chậm hơn tiền cảnh |

## Lưu ý

- Màu **giữ nguyên bản gốc**, chưa ép bảng màu chung.
- Đá vách có viền đen đậm hơn bộ hầm băng; đây là khu khác nên chấp nhận được.
- Nguồn: art do ARTE tạo bằng ChatGPT, nhóm sở hữu, không cần ghi công.
