# Tileset hầm băng (khu 2) – hướng dẫn cho LVL

Pixel art cùng quy ước với tileset khu 1 (CLAUDE.md mục 5): ô **16×16 px**, **PPU 32**, Filter **Point**, không nén. Dùng với Tilemap **Grid Cell Size 0,5**.

- **Palette:** `Palettes/PAL_IceCave` (Window > 2D > Tile Palette).
- **Ảnh ô nền:** `TS_IceCave_Terrain.png`, đã cắt thành 25 sprite `SPR_IceCave_*`. Tile ở `Tiles/TILE_IceCave_*`.
- **Vật trang trí:** `Props/` (18 sprite), đã có tile trong palette.
- **Nền:** `Backgrounds/BG_IceCave_Near.png`, 640×360 px = 20×11,25 ô, vừa đúng một màn hình.

Tile art **không có collider**. Collider vẫn là Tilemap gray-box layer **Ground**. Vẽ art trên một Tilemap riêng, ví dụ `Geometry/Art_IceCave`.

## Ô nền

| Sprite | Dùng cho |
|---|---|
| `Top_01..03` | Mặt sàn có tuyết, 3 biến thể, đặt xen nhau cho đỡ lặp |
| `Fill_Rock`, `Fill_Ice` | Ruột khối; `Fill_Ice` chỉ chèn lác đác |
| `Edge_L`, `Edge_R` | Vách trái/phải (băng bám vách) |
| `Corner_TL`, `Corner_TR` | Góc trên của khối |
| `Ceiling_01` | Mặt dưới trần, cột băng ngắn trong 1 ô |
| `Ceiling_02`, `Ceiling_03` | Trần có cột băng dài, **thòng xuống ô bên dưới** |
| `Corner_BL`, `Corner_BR` | Góc dưới của khối/trần |
| `Notch_A..D` | Ô khuyết góc, nối chỗ khối đổi hướng |
| `Slope45_UpRight`, `Slope45_UpLeft` | Dốc 45°, 1×1 ô |
| `Slope26_UpRight`, `Slope26_UpLeft` | Dốc thoải, **2 ô ngang**; tô vào ô bên trái |
| `Ledge_L`, `Ledge_M`, `Ledge_R` | Bệ băng mỏng (2 ô, 4 ô, 2 ô); tô vào ô trái nhất, mặt bệ nằm ở mép trên ô |

## Vật trang trí

**Neo ở mép trên ô** (treo dưới trần): `Icicle_S/M/L`.

**Neo ở mép dưới ô** (đặt trên sàn):
- `Spikes_S/M/L`: gai băng. Nhớ đặt bẫy gai thật theo T022.
- `Crystal_S/M/L`: tinh thể.
- `SnowPile_01..04`: đống tuyết, đá vụn.
- `IceBlock_Meltable`: vật cản 1×1 ô gameplay, cần **rìu lửa** làm tan.
- `IceWall`: vách băng cao.
- `IcePillar`: cột băng.
- `Campfire_Unlit` / `Campfire_Charred`: đống củi tắt và cháy đen. **Chưa có ngọn lửa**; lửa là VFX của LEAD (T050).

## Nền

Đặt `BG_IceCave_Near` sau tilemap (Sorting Order thấp), parallax chậm. Phần giữa ảnh trong suốt, nên đặt sau nó một màu tối trơn hoặc một lớp nền xa.

## Lưu ý

- Màu đang **giữ nguyên bản gốc**, chưa ép về bảng màu khu 1; nền hơi ngả tím. Sẽ chỉnh khi nhóm chốt bảng màu.
- Mép trái/phải và các góc ngoài được tạo bằng cách **xoay mép tuyết phía trên**, nên cột băng nhỏ trên vách nằm ngang. Nếu thấy lạ, báo ARTE để vẽ lại.
