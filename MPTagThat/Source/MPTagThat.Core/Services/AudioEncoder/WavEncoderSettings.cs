using MPTagThat.Core.Services.Settings.Setting;
using System.IO;

namespace MPTagThat.Core.Services.AudioEncoder.Encoders
{
  /// <summary>WAV (PCM) output — BassEnc handles this natively with the PCM flag.</summary>
  public class WavEncoderSettings : IEncoderSettings
  {
    private readonly Options _options;

    public string Extension => "wav";

    public WavEncoderSettings(Options options) => _options = options;

    // For WAV, BassEnc.EncodeStart is called with EncodeFlags.PCM and the output path
    // as the "command line". BuildCommandLine simply returns the output path.
    public string BuildCommandLine(string encoderDirectory, string outputFile) => outputFile;
  }
}
