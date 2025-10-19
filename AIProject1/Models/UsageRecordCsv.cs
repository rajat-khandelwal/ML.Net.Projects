using CsvHelper.Configuration.Attributes;

namespace AIProject1.Models
{
    public class UsageRecordCsv
    {
        [Index(0)]
        public string Date { get; set; } = string.Empty;
        
        [Index(1)]
        public string Time { get; set; } = string.Empty;
        
        [Index(2)]
        public string Unit { get; set; } = string.Empty;
        
        [Index(3)]
        public float Temperature { get; set; }
        
        [Index(4)]
        public float Usage { get; set; }

        /// <summary>
        /// Converts the CSV record to a UsageRecord domain model
        /// </summary>
        public UsageRecord ToUsageRecord()
        {
            if (!DateOnly.TryParse(Date, out var parsedDate))
                throw new FormatException($"Invalid date format: {Date}");
            
            if (!TimeOnly.TryParse(Time, out var parsedTime))
                throw new FormatException($"Invalid time format: {Time}");

            return new UsageRecord
            {
                Date = parsedDate,
                Time = parsedTime,
                Unit = Unit,
                Temperature = Temperature,
                Usage = Usage
            };
        }
    }
}