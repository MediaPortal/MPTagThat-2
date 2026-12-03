using MPTagThat.Core.Services.Settings.Setting;
using System.IO;

namespace MPTagThat.Core.Services.AudioEncoder.Encoders
{
  /// <summary>WavPack encoder settings.</summary>
  public class WavPackEncoderSettings : IEncoderSettings
  {
    private readonly Options _options;
    public string Extension => "wv";

    public WavPackEncoderSettings(Options options) => _options = options;

    public string BuildCommandLine(string encoderDirectory, string outputFile)
    {
      var wavpack = Path.Combine(encoderDirectory, "wavpack.exe");

      if (_options.MainSettings.RipEncoderWVExpert.Length > 0)
        return $"\"{wavpack}\" {_options.MainSettings.RipEncoderWVExpert} - -o \"{outputFile}\"";

      var preset = _options.MainSettings.RipEncoderWVPreset == "-f" ? "-f" : "-h";
      return $"\"{wavpack}\" {preset} - -o \"{outputFile}\"";
    }
  }
}
