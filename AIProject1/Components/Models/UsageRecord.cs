namespace AIProject1.Models
{
    public class UsageRecord
    {
        public DateOnly Date { get; set; }
        public TimeOnly Time { get; set; }
        public string Unit { get; set; } = string.Empty;
        public float Temperature { get; set; }
        public float Usage { get; set; }
    }
}
