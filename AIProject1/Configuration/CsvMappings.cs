using CsvHelper.Configuration;
using AIProject1.Models;

namespace AIProject1.Configuration
{
    public sealed class UsageRecordCsvMap : ClassMap<UsageRecordCsv>
    {
        public UsageRecordCsvMap()
        {
            Map(m => m.Date).Index(0).Name("Date");
            Map(m => m.Time).Index(1).Name("Time");
            Map(m => m.Unit).Index(2).Name("Unit");
            Map(m => m.Temperature).Index(3).Name("Temperature");
            Map(m => m.Usage).Index(4).Name("Usage");
        }
    }
    
    /// <summary>
    /// Alternative mapping for different CSV formats
    /// </summary>
    public sealed class AlternativeUsageRecordCsvMap : ClassMap<UsageRecordCsv>
    {
        public AlternativeUsageRecordCsvMap()
        {
            // Support for different column names
            Map(m => m.Date).Name("Date", "date", "DATE", "Date/Time").Index(0);
            Map(m => m.Time).Name("Time", "time", "TIME", "Hour").Index(1);
            Map(m => m.Unit).Name("Unit", "unit", "UNIT", "Measurement Unit", "kWh").Index(2);
            Map(m => m.Temperature).Name("Temperature", "temperature", "TEMPERATURE", "Temp", "temp").Index(3);
            Map(m => m.Usage).Name("Usage", "usage", "USAGE", "Consumption", "Energy Usage", "kWh Usage").Index(4);
        }
    }
}