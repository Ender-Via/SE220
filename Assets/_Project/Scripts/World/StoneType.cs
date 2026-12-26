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
        /// <summary>Đổi mã trong file lưu sang viên đá (mã lạ coi như đá đỏ).</summary>
        public static StoneType FromId(string id)
        {
            if (id == StoneId.Yellow) return StoneType.Yellow;
            return id == StoneId.Green ? StoneType.Green : StoneType.Red;
        }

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
