using MPTagThat.Core.Services.Settings.Setting;
using System.IO;

namespace MPTagThat.Core.Services.AudioEncoder.Encoders
{
  /// <summary>Opus encoder settings (uses BassEnc_Opus's options string).</summary>
  public class OpusEncoderSettings : IEncoderSettings
  {
    private readonly Options _options;
    public string Extension => "opus";

    public OpusEncoderSettings(Options options) => _options = options;

    public string BuildCommandLine(string encoderDirectory, string outputFile)
    {
      if (_options.MainSettings.RipOpusExpert.Length > 0)
        return _options.MainSettings.RipOpusExpert;

      return $"--comp {_options.MainSettings.RipOpusComplexity}";
    }
  }
}
