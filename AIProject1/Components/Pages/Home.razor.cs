using Microsoft.AspNetCore.Components.Forms;
using Blazorise.Charts;
using System.Globalization;
using System.Text;
using AIProject1.Services;
using AIProject1.Models;
using AIProject1.Configuration;
using CsvHelper;
using CsvHelper.Configuration;
using Newtonsoft.Json;

namespace AIProject1.Components.Pages
{
    public partial class Home
    {
        private string? uploadMessage = "Ready to upload CSV file...";

        // Chart references and data
        private LineChart<double>? uploadedChart;
        private LineChart<double>? predictedChart;
        private LineChartOptions uploadedChartOptions = new();
        private LineChartOptions predictedChartOptions = new();
        private ChartData<double> uploadedChartData = new();
        private ChartData<double> predictedChartData = new();
        private bool chartsInitialized = false;
        private bool hasData = false;

        // Date range filter properties
        private DateOnly? filterStartDate;
        private DateOnly? filterEndDate;
        private List<DailyUsageData> allDailyData = new();
        private DateOnly predictionStartDate;
        private DateOnly predictionEndDate;

        // Navigation properties for year-over-year comparison
        private int currentYearOffset = -1; // Start with last year (prediction year - 1)
        private List<int> availableYears = new();


        private static string result;
        public class DailyUsageData
        {
            public DateOnly Date { get; set; }
            public double AvgUsage { get; set; }
            public double AvgTemperature { get; set; }
            public string Unit { get; set; } = string.Empty;
        }

        // ML Service
        private ElectricityUsageMLService mlService = new();

        protected override void OnInitialized()
        {            Console.WriteLine("Home component initialized!");
            uploadMessage = "Component loaded. Please select a CSV file to upload.";
        }


        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                Console.WriteLine("Home component first render completed!");
                // Wait a bit for charts to initialize
                await Task.Delay(100);
                chartsInitialized = true;
            }
        }

        private async Task HandleFileSelected(InputFileChangeEventArgs e)
        {
            Console.WriteLine("=== HandleFileSelected method called! ==="); // Debug line
            uploadMessage = "File selection detected...";
            StateHasChanged();

            try
            {
                var file = e.File;
                Console.WriteLine($"File count: {e.FileCount}"); // Debug line
                Console.WriteLine($"File object: {file?.Name ?? "null"}"); // Debug line
                Console.WriteLine($"File size: {file?.Size ?? 0} bytes"); // Debug line

                if (file == null)
                {
                    uploadMessage = "No file selected.";
                    Console.WriteLine("File is null!");
                    StateHasChanged();
                    return;
                }

                // Set max file size to 10MB
                const long maxFileSize = 10 * 1024 * 1024;
                if (file.Size > maxFileSize)
                {
                    uploadMessage = $"File size ({file.Size / 1024 / 1024:F1} MB) exceeds the maximum allowed size of 10 MB.";
                    StateHasChanged();
                    return;
                }
                if (!file.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                {
                    uploadMessage = "Please upload a CSV file.";
                    return;
                }

                uploadMessage = $"Processing file: {file.Name}...";
                StateHasChanged();

                // Parse CSV using CsvHelper with robust error handling
                var records = new List<UsageRecord>();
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

                try
                {
                    // Try with the alternative mapping first (more flexible)
                    csv.Context.RegisterClassMap<AlternativeUsageRecordCsvMap>();

                    var csvRecords = new List<UsageRecordCsv>();
                    var skippedRecords = 0;
                    var processedRecords = 0;

                    // Read records one by one for better error handling
                    await foreach (var csvRecord in csv.GetRecordsAsync<UsageRecordCsv>())
                    {
                        processedRecords++;
                        try
                        {
                            var usageRecord = csvRecord.ToUsageRecord();
                            records.Add(usageRecord);
                        }
                        catch (FormatException ex)
                        {
                            skippedRecords++;
                            Console.WriteLine($"Skipping record {processedRecords}: {ex.Message}");
                        }

                        // Limit processing to prevent memory issues
                        if (processedRecords >= 10000) break;
                    }

                    Console.WriteLine($"CsvHelper processed {processedRecords} records, converted {records.Count}, skipped {skippedRecords}");

                    if (skippedRecords > 0)
                    {
                        uploadMessage += $" (Note: {skippedRecords} invalid records were skipped)";
                        StateHasChanged();
                    }
                }
                catch (Exception csvEx)
                {
                    Console.WriteLine($"CSV parsing error: {csvEx}");
                    uploadMessage = $"CSV parsing error: {csvEx.Message}. Please ensure your CSV has columns: Date, Time, Unit, Temperature, Usage";
                    StateHasChanged();
                    return;
                }

                if (records.Count == 0)
                {
                    uploadMessage = "No valid data found in the CSV file.";
                    return;
                }

                uploadMessage = $"Loaded {records.Count} records. Training ML model...";
                StateHasChanged();

                // Train the ML model with the uploaded data
                mlService.TrainModel(records);

                // Group by date for daily aggregation
                allDailyData = records
                    .GroupBy(r => r.Date)
                    .Select(g => new DailyUsageData
                    {
                        Date = g.Key,
                        AvgUsage = g.Average(r => r.Usage),
                        AvgTemperature = g.Average(r => r.Temperature),
                        Unit = g.First().Unit
                    })
                    .OrderBy(d => d.Date)
                    .ToList();

                // Set up prediction dates
                var lastDay = allDailyData.Last();
                predictionStartDate = lastDay.Date.AddDays(1);
                predictionEndDate = predictionStartDate.AddDays(29);

                // Set default filter to show last year's same period for comparison
                SetDefaultDateFilter();

                // Apply initial filter
                var dailyData = ApplyDateFilter();

                // Prepare uploaded chart data (daily averages) with filtered data
                uploadedChartData = new ChartData<double>
                {
                    Labels = dailyData.Select(r => (object)r.Date.ToString("yyyy-MM-dd")).ToList(),
                    Datasets = new List<ChartDataset<double>>
                    {
                        new LineChartDataset<double>
                        {
                            Label = filterStartDate != null && filterEndDate != null
                                ? $"Historical Usage ({filterStartDate:MMM yyyy} - {filterEndDate:MMM yyyy})"
                                : "Daily Average Usage (kWh)",
                            Data = dailyData.Select(r => (double)r.AvgUsage).ToList(),
                            Fill = false,
                            BorderColor = "#007bff",
                            BackgroundColor = "rgba(0,123,255,0.2)",
                            BorderWidth = 2,
                            PointRadius = 4
                        }
                    }
                };

                // Store temperature data for tooltips
                var temperatureData = dailyData.Select(r => r.AvgTemperature).ToList();

                // Configure chart options
                uploadedChartOptions = new LineChartOptions
                {
                    Responsive = true,
                    Interaction = new ChartInteraction
                    {
                        Intersect = false,
                        Mode = "index"
                    }
                };

                // Add temperature data as a second dataset (scaled for visibility)
                var scaledTemperatureData = temperatureData.Select(temp => temp * 0.1).ToList(); // Scale down for same axis
                var temperatureDataset = new LineChartDataset<double>
                {
                    Label = "Temperature (°C × 0.1)",
                    Data = scaledTemperatureData,
                    Fill = false,
                    BorderColor = "#ff6384",
                    BackgroundColor = "rgba(255,99,132,0.2)",
                    BorderWidth = 1,
                    PointRadius = 2,
                    Hidden = false // Keep visible so users can see temperature correlation
                };

                uploadedChartData.Datasets.Add(temperatureDataset);

                if (chartsInitialized && uploadedChart != null)
                {
                    await uploadedChart.Update();
                }

                // Predict next month (next 30 days)
                if (allDailyData.Count > 0)
                {
                    var lastDayAll = allDailyData.Last();

                    uploadMessage = "Generating predictions...";
                    StateHasChanged();

                    var predicted = mlService.Predict(predictionStartDate, predictionEndDate, (float)lastDayAll.AvgTemperature, lastDayAll.Unit);

                    Console.WriteLine($"Creating prediction chart data with {predicted.Count} predictions");
                    Console.WriteLine($"Sample predictions: {string.Join(", ", predicted.Take(5).Select(p => p.ToString("F2")))}");

                    // Create temperature data for prediction period (use last known temperature with seasonal variation)
                    var predictedTemperatures = Enumerable.Range(0, predicted.Count)
                        .Select(i =>
                        {
                            var baseTemp = lastDayAll.AvgTemperature;
                            // Add some seasonal variation for prediction period
                            var seasonalVariation = Math.Sin(2 * Math.PI * (predictionStartDate.AddDays(i).DayOfYear) / 365.0) * 5;
                            return baseTemp + seasonalVariation;
                        })
                        .ToList();

                    predictedChartData = new ChartData<double>
                    {
                        Labels = Enumerable.Range(0, predicted.Count)
                            .Select(i => (object)predictionStartDate.AddDays(i).ToString("yyyy-MM-dd")).ToList(),
                        Datasets = new List<ChartDataset<double>>
                        {
                            new LineChartDataset<double>
                            {
                                Label = "Predicted Usage (kWh)",
                                Data = predicted.Select(p => (double)p).ToList(),
                                Fill = false,
                                BorderColor = "#28a745",
                                BackgroundColor = "rgba(40,167,69,0.2)",
                                BorderWidth = 2,
                                PointRadius = 4,
                                BorderDash = new List<int> { 5, 5 }
                            }
                        }
                    };

                    predictedChartOptions = new LineChartOptions
                    {
                        Responsive = true,
                        Interaction = new ChartInteraction
                        {
                            Intersect = false,
                            Mode = "index"
                        }
                    };

                    // Add estimated temperature as a second dataset (scaled for same axis)
                    var scaledPredictedTemps = predictedTemperatures.Select(temp => temp * 0.1).ToList();
                    var estimatedTempDataset = new LineChartDataset<double>
                    {
                        Label = "Estimated Temperature (°C × 0.1)",
                        Data = scaledPredictedTemps,
                        Fill = false,
                        BorderColor = "#ff6384",
                        BackgroundColor = "rgba(255,99,132,0.2)",
                        BorderWidth = 1,
                        PointRadius = 2,
                        BorderDash = new List<int> { 10, 5 },
                        Hidden = false
                    };

                    predictedChartData.Datasets.Add(estimatedTempDataset);

                    Console.WriteLine($"Prediction chart data created: Datasets={predictedChartData.Datasets.Count}, DataPoints={predictedChartData.Datasets[0].Data.Count}");

                    // Set hasData to true before chart update
                    hasData = true;
                    StateHasChanged(); // Force UI update to show the chart container

                    // Wait a bit for the UI to render
                    await Task.Delay(300);

                    if (chartsInitialized && predictedChart != null)
                    {
                        Console.WriteLine("Updating predicted chart...");
                        await predictedChart.Update();
                        Console.WriteLine("Predicted chart updated successfully");
                    }
                    else
                    {
                        Console.WriteLine($"Cannot update chart: chartsInitialized={chartsInitialized}, predictedChart={predictedChart != null}");
                    }

                    var totalPredicted = predicted.Sum();
                    var avgDaily = predicted.Average();
                    uploadMessage = $"Successfully processed {records.Count} records and generated 30-day predictions. " +
                                  $"Predicted total: {totalPredicted:F1} kWh, Daily average: {avgDaily:F1} kWh";

                    hasData = true;
                    // Force UI update after all data is ready
                    StateHasChanged();
                }
            }
            catch (Exception ex)
            {
                uploadMessage = $"Error processing file: {ex.Message}";
            }

            StateHasChanged();
        }

        private void TestConnection()
        {
            Console.WriteLine("=== Test button clicked! ===");
            uploadMessage = $"✅ Component is working! Test performed at {DateTime.Now:HH:mm:ss}. Please try selecting a CSV file now.";
            StateHasChanged();
            Console.WriteLine($"Current uploadMessage: {uploadMessage}");
        }

        private async Task TestPredictionChart()
        {
            Console.WriteLine("=== Testing Prediction Chart ===");
            uploadMessage = "Creating test prediction data...";
            StateHasChanged();

            try
            {
                // Create test prediction data
                var testLabels = Enumerable.Range(1, 30)
                    .Select(i => (object)DateTime.Now.AddDays(i).ToString("yyyy-MM-dd"))
                    .ToList();

                var random = new Random();
                var testData = Enumerable.Range(1, 30)
                    .Select(i => (double)(2.5 + Math.Sin(i * 0.3) * 0.8 + random.NextDouble() * 0.6))
                    .ToList();

                // Create test temperature data
                var testTemperatureData = Enumerable.Range(1, 30)
                    .Select(i => 15.0 + Math.Sin(i * 0.2) * 10 + random.NextDouble() * 5)
                    .ToList();

                predictedChartData = new ChartData<double>
                {
                    Labels = testLabels,
                    Datasets = new List<ChartDataset<double>>
                    {
                        new LineChartDataset<double>
                        {
                            Label = "Test Predicted Usage (kWh)",
                            Data = testData,
                            Fill = false,
                            BorderColor = "#28a745",
                            BackgroundColor = "rgba(40,167,69,0.2)",
                            BorderWidth = 2,
                            PointRadius = 4,
                            BorderDash = new List<int> { 5, 5 }
                        }
                    }
                };

                predictedChartOptions = new LineChartOptions
                {
                    Responsive = true,
                    Interaction = new ChartInteraction
                    {
                        Intersect = false,
                        Mode = "index"
                    }
                };

                // Add test temperature as a second dataset (scaled for same axis)
                var scaledTestTemps = testTemperatureData.Select(temp => temp * 0.1).ToList();
                var testTempDataset = new LineChartDataset<double>
                {
                    Label = "Test Temperature (°C × 0.1)",
                    Data = scaledTestTemps,
                    Fill = false,
                    BorderColor = "#ff6384",
                    BackgroundColor = "rgba(255,99,132,0.2)",
                    BorderWidth = 1,
                    PointRadius = 2,
                    BorderDash = new List<int> { 10, 5 },
                    Hidden = false
                };

                predictedChartData.Datasets.Add(testTempDataset);

                hasData = true;
                uploadMessage = "✅ Test prediction chart created! Check if it displays.";
                Console.WriteLine($"Test chart created with {testData.Count} points");

                StateHasChanged();

                // Wait for UI update then update chart
                await Task.Delay(500);

                if (chartsInitialized && predictedChart != null)
                {
                    await predictedChart.Update();
                    Console.WriteLine("Test prediction chart updated");
                }
                else
                {
                    Console.WriteLine($"Chart not ready: initialized={chartsInitialized}, chart={predictedChart != null}");
                }
            }
            catch (Exception ex)
            {
                uploadMessage = $"❌ Test failed: {ex.Message}";
                Console.WriteLine($"Test prediction error: {ex}");
            }

            StateHasChanged();
        }

        private void SetDefaultDateFilter()
        {
            Console.WriteLine($"=== SetDefaultDateFilter called ===");
            Console.WriteLine($"Prediction period: {predictionStartDate} to {predictionEndDate}");
            Console.WriteLine($"Total data records: {allDailyData.Count}");

            if (allDailyData.Count == 0)
            {
                Console.WriteLine("No data available for setting default filter");
                return;
            }

            // Initialize available years for navigation
            InitializeAvailableYears();
            currentYearOffset = -1; // Start with last year

            // Set default filter to show last year's same period as the prediction month
            // This allows easy comparison between predicted and historical data
            var lastYearStart = predictionStartDate.AddYears(-1);
            var lastYearEnd = predictionEndDate.AddYears(-1);

            Console.WriteLine($"Looking for data between {lastYearStart} and {lastYearEnd} (last year same period)");

            // Check if we have data for this period last year
            var hasLastYearData = allDailyData.Any(d => d.Date >= lastYearStart && d.Date <= lastYearEnd);
            var lastYearRecordCount = allDailyData.Count(d => d.Date >= lastYearStart && d.Date <= lastYearEnd);

            Console.WriteLine($"Last year data available: {hasLastYearData}, Record count: {lastYearRecordCount}");

            if (hasLastYearData)
            {
                filterStartDate = lastYearStart;
                filterEndDate = lastYearEnd;
                Console.WriteLine($"✅ Set default filter to last year's same period: {filterStartDate} to {filterEndDate}");
            }
            else
            {
                // Try to find the most recent available year for the same period
                var foundYear = false;
                for (int offset = -2; offset >= -10 && !foundYear; offset--)
                {
                    var candidateStart = predictionStartDate.AddYears(offset);
                    var candidateEnd = predictionEndDate.AddYears(offset);

                    if (allDailyData.Any(d => d.Date >= candidateStart && d.Date <= candidateEnd))
                    {
                        currentYearOffset = offset;
                        filterStartDate = candidateStart;
                        filterEndDate = candidateEnd;
                        foundYear = true;
                        Console.WriteLine($"✅ Set default filter to {candidateStart.Year} same period: {filterStartDate} to {filterEndDate}");
                    }
                }

                if (!foundYear)
                {
                    // Final fallback to showing last 30 days of available data
                    var lastDataDate = allDailyData.Max(d => d.Date);
                    var firstDataDate = allDailyData.Min(d => d.Date);
                    Console.WriteLine($"Data range available: {firstDataDate} to {lastDataDate}");

                    filterStartDate = lastDataDate.AddDays(-29);
                    filterEndDate = lastDataDate;
                    currentYearOffset = 0;
                    Console.WriteLine($"⚠️ No data for same period in any year, showing last 30 days: {filterStartDate} to {filterEndDate}");
                }
            }
        }

        private List<DailyUsageData> ApplyDateFilter()
        {
            if (filterStartDate == null || filterEndDate == null)
                return allDailyData;

            return allDailyData
                .Where(d => d.Date >= filterStartDate && d.Date <= filterEndDate)
                .ToList();
        }

        private async Task OnDateFilterChanged()
        {
            Console.WriteLine($"Date filter changed: {filterStartDate} to {filterEndDate}");

            if (allDailyData.Count == 0)
            {
                Console.WriteLine("No data available for filtering");
                return;
            }

            // Validate dates are within available data range
            var minDate = allDailyData.Min(d => d.Date);
            var maxDate = allDailyData.Max(d => d.Date);

            if (filterStartDate.HasValue && filterStartDate < minDate)
            {
                Console.WriteLine($"Start date {filterStartDate} is before available data, adjusting to {minDate}");
                filterStartDate = minDate;
            }

            if (filterEndDate.HasValue && filterEndDate > maxDate)
            {
                Console.WriteLine($"End date {filterEndDate} is after available data, adjusting to {maxDate}");
                filterEndDate = maxDate;
            }

            var filteredData = ApplyDateFilter();
            Console.WriteLine($"Filtered data: {filteredData.Count} records");

            // Update historical chart with filtered data
            var filteredTemperatureData = filteredData.Select(r => r.AvgTemperature).ToList();

            Console.WriteLine($"Recreating chart data with {filteredData.Count} filtered records");

            // Completely recreate the chart data object to ensure proper updates
            uploadedChartData = new ChartData<double>
            {
                Labels = filteredData.Select(r => (object)r.Date.ToString("yyyy-MM-dd")).ToList(),
                Datasets = new List<ChartDataset<double>>()
            };

            // Add usage dataset
            var usageDataset = new LineChartDataset<double>
            {
                Label = $"Historical Usage ({filterStartDate:MMM yyyy} - {filterEndDate:MMM yyyy})",
                Data = filteredData.Select(r => (double)r.AvgUsage).ToList(),
                Fill = false,
                BorderColor = "#007bff",
                BackgroundColor = "rgba(0,123,255,0.2)",
                BorderWidth = 2,
                PointRadius = 4
            };
            uploadedChartData.Datasets.Add(usageDataset);

            // Add temperature dataset (scaled for same axis)
            var scaledFilteredTemps = filteredTemperatureData.Select(temp => temp * 0.1).ToList();
            var tempDataset = new LineChartDataset<double>
            {
                Label = "Temperature (°C × 0.1)",
                Data = scaledFilteredTemps,
                Fill = false,
                BorderColor = "#ff6384",
                BackgroundColor = "rgba(255,99,132,0.2)",
                BorderWidth = 1,
                PointRadius = 2,
                Hidden = false
            };
            uploadedChartData.Datasets.Add(tempDataset);

            // Update chart options
            uploadedChartOptions = new LineChartOptions
            {
                Responsive = true,
                Interaction = new ChartInteraction
                {
                    Intersect = false,
                    Mode = "index"
                }
            };

            Console.WriteLine($"Chart data recreated: {uploadedChartData.Labels.Count} labels, {uploadedChartData.Datasets.Count} datasets");

            StateHasChanged();

            await Task.Delay(300);
            if (chartsInitialized && uploadedChart != null)
            {
                Console.WriteLine("Attempting to update historical chart...");
                try
                {
                    await uploadedChart.Update();
                    Console.WriteLine("Historical chart updated with filtered data");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error updating chart: {ex.Message}");
                }
            }
            else
            {
                Console.WriteLine($"Chart update skipped: chartsInitialized={chartsInitialized}, uploadedChart={uploadedChart != null}");
            }

            StateHasChanged();
        }

        private async Task ShowAllData()
        {
            if (allDailyData.Count == 0) return;

            filterStartDate = allDailyData.Min(d => d.Date);
            filterEndDate = allDailyData.Max(d => d.Date);

            await OnDateFilterChanged();
        }

        private async Task ResetToLastYearPeriod()
        {
            SetDefaultDateFilter();
            await OnDateFilterChanged();
        }

        private async Task OnStartDateChanged(DateOnly? newStartDate)
        {
            Console.WriteLine($"Start date changed from {filterStartDate} to {newStartDate}");
            filterStartDate = newStartDate;

            // Validate that start date is not after end date
            if (filterStartDate.HasValue && filterEndDate.HasValue && filterStartDate > filterEndDate)
            {
                // Adjust end date to be at least the same as start date
                filterEndDate = filterStartDate.Value.AddDays(30); // Add 30 days as default range
                Console.WriteLine($"Adjusted end date to {filterEndDate} to maintain valid range");
            }

            Console.WriteLine("Manual date change - forcing chart update");
            await OnDateFilterChanged();
            await ForceChartUpdate();
        }

        private async Task OnEndDateChanged(DateOnly? newEndDate)
        {
            Console.WriteLine($"End date changed from {filterEndDate} to {newEndDate}");
            filterEndDate = newEndDate;

            // Validate that end date is not before start date
            if (filterStartDate.HasValue && filterEndDate.HasValue && filterEndDate < filterStartDate)
            {
                // Adjust start date to be at most the same as end date
                filterStartDate = filterEndDate.Value.AddDays(-30); // Subtract 30 days as default range
                Console.WriteLine($"Adjusted start date to {filterStartDate} to maintain valid range");
            }

            Console.WriteLine("Manual date change - forcing chart update");
            await OnDateFilterChanged();
            await ForceChartUpdate();
        }

        private async Task GenerateTestData()
        {
            uploadMessage = "Generating 5 years of test data...";
            StateHasChanged();

            try
            {
                await CsvDataGeneratorService.GenerateFiveYearsCsvData();
                uploadMessage = "✅ Generated 5 years of electricity usage data! Check wwwroot folder for electricity_usage_5_years.csv";
            }
            catch (Exception ex)
            {
                uploadMessage = $"❌ Error generating data: {ex.Message}";
            }

            StateHasChanged();
        }

        private async Task TestDateFilter()
        {
            Console.WriteLine("=== Testing Date Filter ===");
            Console.WriteLine($"Current filterStartDate: {filterStartDate}");
            Console.WriteLine($"Current filterEndDate: {filterEndDate}");
            Console.WriteLine($"Total daily data count: {allDailyData.Count}");

            if (allDailyData.Count > 0)
            {
                var minDate = allDailyData.Min(d => d.Date);
                var maxDate = allDailyData.Max(d => d.Date);
                Console.WriteLine($"Data date range: {minDate} to {maxDate}");

                // Set test dates to middle of available data
                var testStartDate = minDate.AddDays(30);
                var testEndDate = minDate.AddDays(60);

                Console.WriteLine($"Setting test dates: {testStartDate} to {testEndDate}");

                filterStartDate = testStartDate;
                filterEndDate = testEndDate;

                uploadMessage = $"🔧 Date filter test: Set dates to {testStartDate:yyyy-MM-dd} - {testEndDate:yyyy-MM-dd}";
                StateHasChanged();

                await OnDateFilterChanged();

                uploadMessage += $" | Filtered {uploadedChartData.Datasets?.FirstOrDefault()?.Data?.Count ?? 0} records";
            }
            else
            {
                uploadMessage = "❌ No data available for testing date filter";
            }

            StateHasChanged();
        }

        private void InitializeAvailableYears()
        {
            if (allDailyData.Count == 0) return;

            availableYears = allDailyData
                .Select(d => d.Date.Year)
                .Distinct()
                .OrderBy(y => y)
                .ToList();

            Console.WriteLine($"Available years: {string.Join(", ", availableYears)}");
        }

        private async Task NavigateToPreviousYear()
        {
            Console.WriteLine($"Navigate to previous year: current offset = {currentYearOffset}");

            // Calculate the target year for the same period
            var targetYear = predictionStartDate.Year + currentYearOffset - 1;
            Console.WriteLine($"Target year: {targetYear}");

            // Check if we have data for this year
            if (availableYears.Contains(targetYear))
            {
                currentYearOffset--;
                await UpdateDateFilterForCurrentYear();
                Console.WriteLine($"Navigated to previous year: {targetYear}");
            }
            else
            {
                uploadMessage = $"⚠️ No data available for {targetYear}. Available years: {string.Join(", ", availableYears)}";
                StateHasChanged();
                Console.WriteLine($"No data for year {targetYear}");
            }
        }

        private async Task NavigateToNextYear()
        {
            Console.WriteLine($"Navigate to next year: current offset = {currentYearOffset}");

            // Calculate the target year for the same period
            var targetYear = predictionStartDate.Year + currentYearOffset + 1;
            Console.WriteLine($"Target year: {targetYear}");

            // Don't go beyond the prediction year
            if (targetYear >= predictionStartDate.Year)
            {
                uploadMessage = $"⚠️ Cannot navigate beyond {predictionStartDate.Year - 1} (year before predictions)";
                StateHasChanged();
                return;
            }

            // Check if we have data for this year
            if (availableYears.Contains(targetYear))
            {
                currentYearOffset++;
                await UpdateDateFilterForCurrentYear();
                Console.WriteLine($"Navigated to next year: {targetYear}");
            }
            else
            {
                uploadMessage = $"⚠️ No data available for {targetYear}. Available years: {string.Join(", ", availableYears)}";
                StateHasChanged();
                Console.WriteLine($"No data for year {targetYear}");
            }
        }

        private async Task UpdateDateFilterForCurrentYear()
        {
            var targetYear = predictionStartDate.Year + currentYearOffset;

            // Calculate the same month period in the target year
            var targetStartDate = predictionStartDate.AddYears(currentYearOffset);
            var targetEndDate = predictionEndDate.AddYears(currentYearOffset);

            Console.WriteLine($"Setting filter for year {targetYear}: {targetStartDate} to {targetEndDate}");

            // Check if we actually have data in this range
            var dataInRange = allDailyData.Any(d => d.Date >= targetStartDate && d.Date <= targetEndDate);

            if (dataInRange)
            {
                filterStartDate = targetStartDate;
                filterEndDate = targetEndDate;

                Console.WriteLine($"Updating date filter and forcing chart refresh...");
                await OnDateFilterChanged();

                // Additional force update
                await ForceChartUpdate();

                var recordCount = allDailyData.Count(d => d.Date >= targetStartDate && d.Date <= targetEndDate);
                uploadMessage = $"📅 Showing {targetStartDate:MMM yyyy} data ({recordCount} records) - Same period as predictions";
            }
            else
            {
                uploadMessage = $"⚠️ No data available for the period {targetStartDate:MMM yyyy} - {targetEndDate:MMM yyyy}";
            }

            StateHasChanged();
        }

        private bool CanNavigatePrevious()
        {
            if (availableYears.Count == 0) return false;

            var targetYear = predictionStartDate.Year + currentYearOffset - 1;
            return availableYears.Contains(targetYear);
        }

        private bool CanNavigateNext()
        {
            if (availableYears.Count == 0) return false;

            var targetYear = predictionStartDate.Year + currentYearOffset + 1;
            return targetYear < predictionStartDate.Year && availableYears.Contains(targetYear);
        }

        private string GetCurrentDisplayYear()
        {
            if (allDailyData.Count == 0) return "N/A";

            var currentYear = predictionStartDate.Year + currentYearOffset;
            return currentYear.ToString();
        }

        private async Task NavigateToSpecificYear(int targetYear)
        {
            Console.WriteLine($"Navigate to specific year: {targetYear}");

            // Calculate the required offset
            var requiredOffset = targetYear - predictionStartDate.Year;

            // Don't allow navigation to or beyond prediction year
            if (requiredOffset >= 0)
            {
                uploadMessage = $"⚠️ Cannot navigate to {targetYear} - must be before prediction year ({predictionStartDate.Year})";
                StateHasChanged();
                return;
            }

            // Check if we have data for this year in the same period
            var targetStartDate = predictionStartDate.AddYears(requiredOffset);
            var targetEndDate = predictionEndDate.AddYears(requiredOffset);

            var hasData = allDailyData.Any(d => d.Date >= targetStartDate && d.Date <= targetEndDate);

            if (hasData)
            {
                currentYearOffset = requiredOffset;
                await UpdateDateFilterForCurrentYear();
                Console.WriteLine($"Jumped to year: {targetYear}");
            }
            else
            {
                uploadMessage = $"⚠️ No data available for {targetStartDate:MMM yyyy} - {targetEndDate:MMM yyyy}";
                StateHasChanged();
            }
        }

        private async Task ForceChartUpdate()
        {
            Console.WriteLine("Forcing chart update...");

            if (!chartsInitialized)
            {
                Console.WriteLine("Charts not initialized, skipping force update");
                return;
            }

            // Force UI to re-render
            StateHasChanged();

            // Wait for DOM to update
            await Task.Delay(500);

            // Update both charts with multiple methods
            if (uploadedChart != null)
            {
                try
                {
                    Console.WriteLine("Force updating historical chart...");

                    // Try multiple update methods
                    await uploadedChart.Clear();
                    await Task.Delay(100);
                    await uploadedChart.Update();
                    await Task.Delay(100);

                    Console.WriteLine("Historical chart force updated successfully");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error force updating historical chart: {ex.Message}");

                    // Fallback: try just update
                    try
                    {
                        await uploadedChart.Update();
                    }
                    catch (Exception ex2)
                    {
                        Console.WriteLine($"Fallback update also failed: {ex2.Message}");
                    }
                }
            }
            else
            {
                Console.WriteLine("uploadedChart is null");
            }

            if (predictedChart != null)
            {
                try
                {
                    Console.WriteLine("Force updating prediction chart...");
                    await predictedChart.Clear();
                    await Task.Delay(100);
                    await predictedChart.Update();
                    await Task.Delay(100);
                    Console.WriteLine("Prediction chart force updated successfully");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error force updating prediction chart: {ex.Message}");
                }
            }
            else
            {
                Console.WriteLine("predictedChart is null");
            }

            StateHasChanged();
            uploadMessage = "🔄 Charts force refreshed at " + DateTime.Now.ToString("HH:mm:ss");
        }

        private async Task RecreateChart()
        {
            Console.WriteLine("Recreating chart by temporarily hiding and showing...");

            // Temporarily hide charts
            hasData = false;
            StateHasChanged();

            await Task.Delay(200);

            // Show charts again
            hasData = true;
            StateHasChanged();

            await Task.Delay(300);

            // Force update
            await ForceChartUpdate();

            uploadMessage = "🔄 Charts recreated at " + DateTime.Now.ToString("HH:mm:ss");
        }
    }
}