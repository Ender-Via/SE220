namespace Woodcutter.World
{
    /// <summary>Ba viên đá màu, để chọn trong Inspector. Đổi sang mã trong file lưu bằng <see cref="StoneTypeExtensions.ToId"/>.</summary>
    public enum StoneType
    {
        Red,
        Yellow,
        Green
    }

    public static class StoneTypeExtensions
    {
        /// <summary>Mã viên đá dùng trong file lưu ("red", "yellow", "green").</summary>
        public static string ToId(this StoneType stone)
        {
            switch (stone)
            {
                case StoneType.Yellow: return StoneId.Yellow;
                case StoneType.Green: return StoneId.Green;
                default: return StoneId.Red;
            }
        }
    }
}
