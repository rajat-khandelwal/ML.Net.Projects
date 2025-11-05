using AIChatApp.Services.Ingestion;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace AIChatApp.Components
{
    public partial class DocumentUpload
    {
        [Inject] public DataIngestor dataIngestor { get; set; } = default!;
        [Inject] public IWebHostEnvironment Env { get; set; } = default!;

        private string? StatusMessage;

        private async Task OnInputFileChange(InputFileChangeEventArgs e)
        {
            var uploadsFolder = Path.Combine(Env.WebRootPath, "Data");
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var uploadedFiles = new List<string>();
            var pdfUploaded = false;
            foreach (var file in e.GetMultipleFiles())
            {
                var filePath = Path.Combine(uploadsFolder, file.Name);
                using var stream = file.OpenReadStream(long.MaxValue); // Adjust max size as needed
                using var fileStream = File.Create(filePath);
                await stream.CopyToAsync(fileStream);
                uploadedFiles.Add(file.Name);
                pdfUploaded = true;
            }
            StatusMessage = $"Uploaded {e.FileCount} file(s) to /wwwroot/Data:<br><ul>" + string.Join("", uploadedFiles.Select(f => $"<li>{f}</li>")) + "</ul>";
            if (pdfUploaded)
            {
                await dataIngestor.IngestDataAsync(new PDFDirectorySource(uploadsFolder));
                StatusMessage += "<br>Ingestion attempted for supported files.";
            }
        }
    }
}