namespace MPTagThat.Core.Services.AudioEncoder
{
  /// <summary>
  /// Represents the configuration for a single encoder format.
  /// Implementations build the command-line string that BassEnc.EncodeStart requires.
  /// </summary>
  public interface IEncoderSettings
  {
    /// <summary>The file extension to append to the output file (e.g. "mp3").</summary>
    string Extension { get; }

    /// <summary>
    /// Builds the full command-line string for the external encoder process.
    /// The encoder must read PCM audio from stdin and write the encoded output to
    /// the file specified by <paramref name="outputFile"/>.
    /// </summary>
    string BuildCommandLine(string encoderDirectory, string outputFile);
  }
}
