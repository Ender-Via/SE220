namespace Woodcutter.Core
{
    /// <summary>
    /// Dữ liệu boss cho thanh máu boss (BossHealthBarUI). Boss 1 và boss cuối dùng chung.
    /// </summary>
    public interface IBossHealthSource
    {
        /// <summary>Khóa tên boss trong file ngôn ngữ (vi.json).</summary>
        string DisplayNameKey { get; }
        int CurrentHp { get; }
        int MaxHp { get; }
        /// <summary>Phần giáp còn lại 0–1 (0 = không có giáp).</summary>
        float ArmorRatio { get; }
        bool IsDead { get; }
        /// <summary>Đã vào trận (người chơi tới gần): thanh máu hiện ra.</summary>
        bool IsEngaged { get; }
        /// <summary>Mốc chuyển giai đoạn 0–1 để vẽ vạch trên thanh máu (0 = không vẽ).</summary>
        float PhaseMarker { get; }
    }
}
