using MPTagThat.Core.Services.Settings.Setting;
using System.IO;

namespace MPTagThat.Core.Services.AudioEncoder.Encoders
{
  /// <summary>Musepack (MPC) encoder settings.</summary>
  public class MpcEncoderSettings : IEncoderSettings
  {
    private readonly Options _options;
    public string Extension => "mpc";

    public MpcEncoderSettings(Options options) => _options = options;

    public string BuildCommandLine(string encoderDirectory, string outputFile)
    {
      var mpcenc = Path.Combine(encoderDirectory, "mpcenc.exe");

      if (_options.MainSettings.RipEncoderMPCExpert.Length > 0)
        return $"\"{mpcenc}\" {_options.MainSettings.RipEncoderMPCExpert} - \"{outputFile}\"";

      return $"\"{mpcenc}\" --{_options.MainSettings.RipEncoderMPCPreset.ToLower()} - \"{outputFile}\"";
    }
  }
}
