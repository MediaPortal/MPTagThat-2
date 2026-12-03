using MPTagThat.Core.Services.Settings.Setting;
using System.IO;

namespace MPTagThat.Core.Services.AudioEncoder.Encoders
{
  /// <summary>Ogg Vorbis encoder settings (uses BassEnc_Ogg's options string, not a command line).</summary>
  public class OggEncoderSettings : IEncoderSettings
  {
    private readonly Options _options;
    public string Extension => "ogg";

    public OggEncoderSettings(Options options) => _options = options;

    // BassEnc_Ogg.Start takes an OGGENC-style options string, not a full command line.
    // We signal this by returning just the options; the caller checks the type.
    public string BuildCommandLine(string encoderDirectory, string outputFile)
    {
      if (_options.MainSettings.RipOggExpert.Length > 0)
        return _options.MainSettings.RipOggExpert;

      return $"-q {_options.MainSettings.RipOggQuality}";
    }
  }
}
