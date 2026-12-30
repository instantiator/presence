using Presence.SocialFormat.Lib.DTO;

namespace Presence.SocialFormat.Lib.IO;

/// <summary>Reads a request for a thread from text in a particular format.</summary>
public interface IFormatParser
{
    /// <summary>Reads the thread's title, message and tags.</summary>
    ThreadCompositionRequest ToRequest(string text);
}
