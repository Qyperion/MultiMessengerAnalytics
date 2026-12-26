using MultiMessengerAnalytics.Domain;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>A database counts together with the files it keeps beside itself.</summary>
/// <param name="WindowCache">The browser profile of the desktop app's window; nothing in a host without one.</param>
public readonly record struct DataFolderFiles(ByteSize Total, ByteSize Cache, ByteSize Diagnostics, ByteSize WindowCache = default);
