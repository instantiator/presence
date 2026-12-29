using Presence.SocialFormat.Lib.DTO;

namespace Presence.SocialFormat.Lib.IO;

/// <summary>Writes composed threads as text in a particular format.</summary>
public interface IFormatWriter
{
    /// <summary>Writes the thread for each network, including any errors.</summary>
    string ToString(ThreadCompositionResponse response);
}
