using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using YoutubeExplode;
using YoutubeExplode.Videos;
using YoutubeExplode.Converter;

[ApiController]
[Route("api/[controller]")]
public class YouTubeController : ControllerBase
{
    private readonly YoutubeClient _youtubeClient;
    private readonly string _downloadFolder = "wwwroot/Downloads";
    private readonly string _downloadLink = "Downloads";
    private readonly ILogger<YouTubeController> _logger;
    public YouTubeController(ILogger<YouTubeController> logger)
    {
        _youtubeClient = new YoutubeClient();
        // Create the download folder if it doesn't exist
        if (!Directory.Exists(_downloadFolder))
        {
            Directory.CreateDirectory(_downloadFolder);
        }
        _logger = logger;
    }

    // Endpoint to download YouTube video as MP4
    [HttpPost("download/mp4")]
    public async Task<IActionResult> DownloadMp4([FromBody] DownloadRequest request)
    {
        if (YoutubeExplode.Videos.VideoId.TryParse(request.Url) == null)
        {
            _logger.LogInformation("Invalid YouTube URL.");
            return BadRequest("Invalid YouTube URL.");
        }

        try
        {
            var video = await _youtubeClient.Videos.GetAsync(request.Url);
            var sanitizedTitle = SanitizeFileName(video.Title);
            var outputFilePath = Path.Combine(_downloadFolder, $"{sanitizedTitle}.mp4");

            await _youtubeClient.Videos.DownloadAsync(request.Url, outputFilePath, builder => builder
                .SetContainer("mp4")
                .SetPreset(ConversionPreset.UltraFast)
            );

            var fileUrl = $"{Request.Scheme}://{Request.Host}/{_downloadLink}/{sanitizedTitle}.mp4";
            return Ok(new { url = fileUrl });
        
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.Message,ex);
            return StatusCode(500, $"An error occurred: {ex.Message}");
        }
    }

    // Endpoint to download YouTube video as MP3
    [HttpPost("download/mp3")]
    public async Task<IActionResult> DownloadMp3([FromBody] DownloadRequest request)
    {
        if (YoutubeExplode.Videos.VideoId.TryParse(request.Url) == null)
        {
            return BadRequest("Invalid YouTube URL.");
        }

        try
        {
            var video = await _youtubeClient.Videos.GetAsync(request.Url);
            var sanitizedTitle = SanitizeFileName(video.Title);
            var outputFilePath = Path.Combine(_downloadFolder, $"{sanitizedTitle}.mp3");

            await _youtubeClient.Videos.DownloadAsync(request.Url, outputFilePath, builder => builder
                .SetContainer("mp3")
                .SetPreset(ConversionPreset.UltraFast)
            );
            var fileUrl = $"{Request.Scheme}://{Request.Host}/{_downloadLink}/{sanitizedTitle}.mp3";
            return Ok(new { url = fileUrl });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.Message, ex);
            return StatusCode(500, $"An error occurred: {ex.Message}");
        }
    }

    // Helper method to sanitize file names
    private string SanitizeFileName(string fileName)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        return string.Join("_", fileName.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries)).Trim();
    }
}

// Request model for the download endpoints
public class DownloadRequest
{
    public string Url { get; set; }
}