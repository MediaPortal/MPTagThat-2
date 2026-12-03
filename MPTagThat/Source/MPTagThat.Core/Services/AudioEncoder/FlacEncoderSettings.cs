using MPTagThat.Core.Services.Settings.Setting;
using System.IO;

namespace MPTagThat.Core.Services.AudioEncoder.Encoders
{
  /// <summary>FLAC encoder settings.</summary>
  public class FlacEncoderSettings : IEncoderSettings
  {
    private readonly Options _options;
    public string Extension => "flac";

    public FlacEncoderSettings(Options options) => _options = options;

    public string BuildCommandLine(string encoderDirectory, string outputFile)
    {
      var flac = Path.Combine(encoderDirectory, "flac.exe");

      if (_options.MainSettings.RipFlacExpert.Length > 0)
        return $"\"{flac}\" {_options.MainSettings.RipFlacExpert} - -o \"{outputFile}\"";

      // --padding=1024 adds the tagging padding block, matching the old FLAC_Padding = 1024
      return $"\"{flac}\" --best --padding=1024 -{_options.MainSettings.RipFlacQuality} - -o \"{outputFile}\"";
    }
  }
}
