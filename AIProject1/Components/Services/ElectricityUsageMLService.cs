using System.Globalization;
using System.Text;
using Microsoft.ML;
using Microsoft.ML.Data;
using AIProject1.Models;

namespace AIProject1.Services
{
    public partial class ElectricityUsageMLService
    {
        private readonly string _modelPath = "model.zip";
        private readonly MLContext _mlContext = new();

        public class UsagePrediction
        {
            [ColumnName("Score")]
            public float Usage { get; set; }
        }

        public void TrainModel(IEnumerable<UsageRecord> records)
        {
            try
            {
                Console.WriteLine("Starting ML model training...");
                
                var data = records.Select(r => new UsageRecordML
                {
                    Date = r.Date.ToString("yyyy-MM-dd"),
                    Time = r.Time.ToString("HH:mm"),
                    Unit = r.Unit,
                    Temperature = 0,
                    Usage = r.Usage
                });

                var dataView = _mlContext.Data.LoadFromEnumerable(data);
                Console.WriteLine($"Loaded {records.Count()} records into ML context");
                
                // Create a comprehensive pipeline that properly handles the label
                var pipeline = _mlContext.Transforms.Text.FeaturizeText("UnitFeatures", nameof(UsageRecordML.Unit))
                    .Append(_mlContext.Transforms.Text.FeaturizeText("DateFeatures", nameof(UsageRecordML.Date)))
                    .Append(_mlContext.Transforms.Text.FeaturizeText("TimeFeatures", nameof(UsageRecordML.Time)))
                    .Append(_mlContext.Transforms.Concatenate("Features", "UnitFeatures", "DateFeatures", "TimeFeatures"))
                    .Append(_mlContext.Transforms.CopyColumns("Label", nameof(UsageRecordML.Usage))) // This creates the Label column!
                    .Append(_mlContext.Regression.Trainers.FastTree());

                Console.WriteLine("Training ML model...");
                var model = pipeline.Fit(dataView);
                
                Console.WriteLine($"Saving model to {_modelPath}...");
                _mlContext.Model.Save(model, dataView.Schema, _modelPath);
                
                Console.WriteLine("ML model trained and saved successfully!");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error training ML model: {ex}");
                throw new InvalidOperationException($"Failed to train ML model: {ex.Message}", ex);
            }
        }

        public List<float> Predict(DateOnly startDate, DateOnly endDate, float temperature, string unit)
        {
            try
            {
                Console.WriteLine($"Loading model from {_modelPath}...");
                
                if (!File.Exists(_modelPath))
                {
                    throw new FileNotFoundException($"Model file not found at {_modelPath}. Please train the model first.");
                }

                var model = _mlContext.Model.Load(_modelPath, out _);
                var predEngine = _mlContext.Model.CreatePredictionEngine<UsageRecordML, UsagePrediction>(model);
                var predictions = new List<float>();
                
                Console.WriteLine($"Generating predictions from {startDate} to {endDate}...");
                
                for (var date = startDate; date <= endDate; date = date.AddDays(1))
                {
                    var input = new UsageRecordML
                    {
                        Date = date.ToString("yyyy-MM-dd"),
                        Time = "12:00", // Use noon as a standard time
                        Unit = unit,
                        Temperature = 0, //no temprature data,
                        Usage = 0 // Not used for prediction
                    };
                    
                    var prediction = predEngine.Predict(input);
                    predictions.Add(Math.Max(0, prediction.Usage)); // Ensure non-negative predictions
                }
                
                Console.WriteLine($"Generated {predictions.Count} predictions");
                return predictions;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error during prediction: {ex}");
                throw new InvalidOperationException($"Failed to generate predictions: {ex.Message}", ex);
            }
        }
    }
}
