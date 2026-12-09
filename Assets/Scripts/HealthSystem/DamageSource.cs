namespace HealthSystem
{
    /// <summary>
    /// Phân loại nguồn gốc sát thương
    /// </summary>
    public enum DamageSource
    {
        Generic,    // Sát thương chung
        Explosion = 2,  // Bom / lựu đạn / thùng nổ
        Fall = 3        // Rơi từ trên cao xuống đất
    }
}
