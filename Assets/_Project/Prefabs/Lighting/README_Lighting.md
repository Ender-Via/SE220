# Ánh sáng hang tối (T032) – hướng dẫn cho LVL, SYS, GAME

Dùng **URP 2D Lights** cho hang tối R2-01, R2-02. Xem mẫu ở `Scenes/Sandbox/Sandbox_DarkCave.unity`.

Đèn chỉ tác động lên sprite dùng vật liệu **Sprite-Lit-Default**. Không dùng Sprites-Default cho hình trong hang.

## Prefab đèn

| Prefab | Màu | Bán kính | Cường độ | Dùng cho |
|---|---|---|---|---|
| `PF_Light_Campfire` | Cam | 7 ô | 2,4 (bập bùng) | Đống lửa |
| `PF_Light_FireAxe` | Cam đậm | 6 ô | 2,8 | Lóe sáng khi vung rìu lửa |
| `PF_Light_PlayerAura` | Vàng ấm | 4 ô | 1,35 | Quầng sáng quanh ông tiều phu |
| `PF_Light_Crystal` | Xanh băng | 2,2 ô | 0,9 | Tinh thể, đánh dấu đường đi |

Muốn bập bùng khác đi thì sửa `ANIM_Light_CampfireFlicker`; cường độ và bán kính của `PF_Light_Campfire` do animation này quyết định.

## Độ tối của phòng – SYS

Đèn nền (Global Light 2D) hang tối: cường độ **0,14**, màu **(0.55, 0.70, 1.00)**. Phòng bình thường: cường độ 1, màu trắng.

Mỗi Sorting Layer chỉ được có **một** Global Light, nên không đặt thêm Global Light trong scene phòng khi scene nền đã có. Cần code đổi cường độ và màu của đèn nền khi vào phòng tối.

## Đống lửa – SYS

Đặt `PF_Light_Campfire` làm con của `Visual/Flame` trong `PF_Campfire`, vị trí (0; 0,3). `Flame` chỉ bật khi đống lửa được thắp, nên đèn tự bật theo, **không cần code**.

## Rìu lửa và quầng sáng – GAME

- `PF_Light_FireAxe`: con của nhân vật, mặc định tắt, bật trong lúc `FireAxeState` chạy.
- `PF_Light_PlayerAura`: con của nhân vật, bật khi đã có đá đỏ và đang ở phòng tối. **Đề xuất, nhóm chưa chốt.** Lý do: một nhát rìu lửa chỉ kéo dài khoảng nửa giây rồi phải hồi 1,5 giây, không đủ để soi đường.

## Lưu ý cho LVL

- Hồi màu phủ lên **sau** ánh sáng: phòng chưa hồi màu thì lửa vẫn sáng nhưng thành màu xám. R2-01, R2-02, R2-03 đã có `ColorRestoreZone` đá đỏ nên ánh lửa giữ màu cam. Phòng tối mới cũng cần zone này.
- Gai, vực và mép bệ trong hang tối nên có đèn tinh thể hoặc đống lửa ở gần.
- Không đặt quá nhiều đèn lớn chồng nhau trong một màn hình, sẽ bị cháy sáng.
