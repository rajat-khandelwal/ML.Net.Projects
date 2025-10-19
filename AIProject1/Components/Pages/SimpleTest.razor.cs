using Microsoft.AspNetCore.Components.Forms;
using System.Globalization;
using AIProject1.Models;
using AIProject1.Configuration;
using CsvHelper;
using CsvHelper.Configuration;

namespace AIProject1.Components.Pages
{
    public partial class SimpleTest
    {
        private string statusMessage = "Ready to test CSV upload...";
        private List<UsageRecord> csvData = new();

        protected override void OnInitialized()
        {
            Console.WriteLine("SimpleTest component initialized!");
        }

        private void TestButton()
        {
            Console.WriteLine("=== Simple test button clicked! ===");
            statusMessage = $"? Simple test component working! Time: {DateTime.Now:HH:mm:ss}";
            StateHasChanged();
        }

        private async Task HandleFileSelected(InputFileChangeEventArgs e)
        {
            Console.WriteLine("=== SimpleTest HandleFileSelected called! ===");
            statusMessage = "Processing file...";
            StateHasChanged();

            try
            {
                var file = e.File;
                if (file == null)
                {
                    statusMessage = "No file selected.";
                    return;
                }

                Console.WriteLine($"File: {file.Name}, Size: {file.Size} bytes");

                if (!file.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                {
                    statusMessage = "Please select a CSV file.";
                    return;
                }

                const long maxSize = 10 * 1024 * 1024; // 10MB
                if (file.Size > maxSize)
                {
                    statusMessage = $"File too large. Max size: 10MB";
                    return;
                }

                statusMessage = $"Reading file: {file.Name}...";
                StateHasChanged();

                csvData.Clear();
                using var reader = new StreamReader(file.OpenReadStream());
                
                var config = new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    HasHeaderRecord = true,
                    TrimOptions = TrimOptions.Trim,
                    BadDataFound = null,
                    MissingFieldFound = null,
                    HeaderValidated = null,
                    PrepareHeaderForMatch = args => args.Header.ToLower().Trim()
                };
                
                using var csv = new CsvReader(reader, config);
                csv.Context.RegisterClassMap<AlternativeUsageRecordCsvMap>();
                
                var processedCount = 0;
                var skipCount = 0;
                
                await foreach (var csvRecord in csv.GetRecordsAsync<UsageRecordCsv>())
                {
                    if (processedCount >= 1000) break; // Limit for testing
                    
                    try
                    {
                        var usageRecord = csvRecord.ToUsageRecord();
                        csvData.Add(usageRecord);
                        processedCount++;
                    }
                    catch (FormatException ex)
                    {
                        skipCount++;
                        Console.WriteLine($"Skipping invalid record: {ex.Message}");
                    }
                }
                
                Console.WriteLine($"CsvHelper processed {processedCount} valid records, skipped {skipCount}");

                if (skipCount > 0)
                {
                    statusMessage = $"? Successfully loaded {csvData.Count} records from {file.Name} (skipped {skipCount} invalid records)";
                }
                else
                {
                    statusMessage = $"? Successfully loaded {csvData.Count} records from {file.Name}";
                }
                Console.WriteLine($"Final result: {csvData.Count} valid records loaded");
            }
            catch (Exception ex)
            {
                statusMessage = $"? Error: {ex.Message}";
                Console.WriteLine($"Error in HandleFileSelected: {ex}");
            }

            StateHasChanged();
        }
    }
}