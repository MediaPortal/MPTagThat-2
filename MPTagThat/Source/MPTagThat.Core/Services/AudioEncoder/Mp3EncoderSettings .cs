using MPTagThat.Core.Services.Settings.Setting;
using System;
using System.IO;

namespace MPTagThat.Core.Services.AudioEncoder.Encoders
{
  /// <summary>LAME MP3 encoder settings.</summary>
  public class Mp3EncoderSettings : IEncoderSettings
  {
    private readonly Options _options;
    public string Extension => "mp3";

    public Mp3EncoderSettings(Options options) => _options = options;

    public string BuildCommandLine(string encoderDirectory, string outputFile)
    {
      var lame = Path.Combine(encoderDirectory, "lame.exe");

      if (_options.MainSettings.RipLameExpert.Length > 0)
        return $"\"{lame}\" {_options.MainSettings.RipLameExpert} - \"{outputFile}\"";

      string preset;
      if (_options.MainSettings.RipLamePreset == (int)Options.LamePreset.ABR)
        preset = $"--abr {_options.MainSettings.RipLameABRBitRate}";
      else
        preset = $"--preset {Enum.GetName(typeof(Options.LamePreset), _options.MainSettings.RipLamePreset)?.ToLower()}";

      // -r = raw PCM input, -s 44100 = sample rate (adjust as needed), - = stdin, output file
      return $"\"{lame}\" -r {preset} - \"{outputFile}\"";
    }
  }
}
