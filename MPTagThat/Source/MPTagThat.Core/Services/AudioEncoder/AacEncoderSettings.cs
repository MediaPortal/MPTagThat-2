using MPTagThat.Core.Services.Settings.Setting;
using System.IO;

namespace MPTagThat.Core.Services.AudioEncoder.Encoders
{
  /// <summary>FAAC / AAC encoder settings.</summary>
  public class AacEncoderSettings : IEncoderSettings
  {
    private readonly Options _options;
    public string Extension => "m4a";

    public AacEncoderSettings(Options options) => _options = options;

    public string BuildCommandLine(string encoderDirectory, string outputFile)
    {
      var faac = Path.Combine(encoderDirectory, "faac.exe");

      if (_options.MainSettings.RipFAACExpert.Length > 0)
        return $"\"{faac}\" {_options.MainSettings.RipFAACExpert} - -o \"{outputFile}\"";

      return $"\"{faac}\" -q {_options.MainSettings.RipFAACQuality} --mpeg-vers 4 -w - -o \"{outputFile}\"";
    }
  }
}
