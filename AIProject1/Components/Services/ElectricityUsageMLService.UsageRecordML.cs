using Microsoft.ML.Data;

namespace AIProject1.Services
{
    public partial class ElectricityUsageMLService
    {
        public class UsageRecordML
        {
            [LoadColumn(0)] public string Date { get; set; } = string.Empty;
            [LoadColumn(1)] public string Time { get; set; } = string.Empty;
            [LoadColumn(2)] public string Unit { get; set; } = string.Empty;
            [LoadColumn(3)] public float Temperature { get; set; }
            [LoadColumn(4)] public float Usage { get; set; }
        }
    }
}
