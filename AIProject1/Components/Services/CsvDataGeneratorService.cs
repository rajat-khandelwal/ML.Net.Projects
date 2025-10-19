using System;
using System.IO;
using System.Text;
using System.Globalization;

namespace AIProject1.Services
{
    public class CsvDataGeneratorService
    {
        public static async Task GenerateFiveYearsCsvData(string filePath = "wwwroot/electricity_usage_5_years.csv")
        {
            var csv = new StringBuilder();
            csv.AppendLine("Date,Time,Unit,Temperature,Usage");

            var startDate = new DateOnly(2019, 1, 1);
            var endDate = new DateOnly(2025, 09, 30);
            var random = new Random(42); // Fixed seed for reproducible results

            Console.WriteLine($"Generating data from {startDate} to {endDate}...");

            for (var date = startDate; date <= endDate; date = date.AddDays(1))
            {
                // Calculate seasonal temperature variations
                var dayOfYear = date.DayOfYear;
                var seasonalTemp = CalculateSeasonalTemperature(dayOfYear, random);
                
                // Calculate usage based on temperature (higher usage in extreme temperatures)
                var usage = CalculateUsageFromTemperature(seasonalTemp, dayOfYear, random);
                
                // Add some weekend variation (slightly different patterns)
                if (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday)
                {
                    usage *= 0.85f + (float)random.NextDouble() * 0.3f; // Weekend usage variation
                }

                // Add some holiday effects (Christmas, New Year, etc.)
                if (IsHoliday(date))
                {
                    usage *= 0.7f + (float)random.NextDouble() * 0.4f; // Holiday usage variation
                }

                csv.AppendLine($"{date:yyyy-MM-dd},12:00,kWh,{seasonalTemp:F1},{usage:F1}");
            }

            await File.WriteAllTextAsync(filePath, csv.ToString());
            var totalDays = (endDate.DayNumber - startDate.DayNumber + 1);
            Console.WriteLine($"Generated {totalDays} days of data in {filePath}");
            Console.WriteLine($"File size: approximately {csv.Length / 1024}KB");
        }

        private static float CalculateSeasonalTemperature(int dayOfYear, Random random)
        {
            // Base seasonal temperature curve (Northern Hemisphere)
            // Peak summer around July (day 200), coldest winter around January (day 15)
            var seasonalBase = 15 + 25 * Math.Sin(2 * Math.PI * (dayOfYear - 81) / 365.25);
            
            // Add daily variation (weather fluctuations)
            var dailyVariation = (random.NextDouble() - 0.5) * 10;
            
            // Add some year-to-year climate variation
            var yearVariation = (random.NextDouble() - 0.5) * 3;
            
            return (float)(seasonalBase + dailyVariation + yearVariation);
        }

        private static float CalculateUsageFromTemperature(float temperature, int dayOfYear, Random random)
        {
            float baseUsage;
            
            if (temperature < 5) // Cold weather - heating needed
            {
                baseUsage = 3.5f + (5 - temperature) * 0.25f;
            }
            else if (temperature > 28) // Hot weather - cooling needed  
            {
                baseUsage = 2.5f + (temperature - 28) * 0.12f;
            }
            else // Mild weather - minimal heating/cooling
            {
                baseUsage = 1.8f + (float)Math.Sin(2 * Math.PI * dayOfYear / 365.25) * 0.3f;
            }

            // Add time-of-year variations (more usage in winter/summer)
            var seasonalMultiplier = 1.0f + 0.2f * (float)Math.Cos(2 * Math.PI * (dayOfYear - 15) / 365.25);
            
            // Add random daily variation (±25%)
            var variation = 1 + ((float)random.NextDouble() - 0.5f) * 0.5f;
            
            // Ensure reasonable usage range
            return Math.Max(0.8f, Math.Min(6.0f, baseUsage * seasonalMultiplier * variation));
        }

        private static bool IsHoliday(DateOnly date)
        {
            // Major holidays that might affect electricity usage
            return date.Month == 12 && (date.Day == 24 || date.Day == 25 || date.Day == 31) || // Christmas/New Year
                   date.Month == 1 && date.Day == 1 || // New Year's Day
                   date.Month == 7 && date.Day == 4 || // Independence Day (US)
                   date.Month == 11 && date.Day >= 22 && date.Day <= 28 && date.DayOfWeek == DayOfWeek.Thursday; // Thanksgiving (US)
        }
    }
}