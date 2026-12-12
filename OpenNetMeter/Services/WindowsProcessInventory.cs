using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;

namespace OpenNetMeter.Services;

internal static class WindowsProcessInventory
{
    public static IReadOnlyCollection<string> ReadNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    var name = process.ProcessName;
                    if (!string.IsNullOrWhiteSpace(name))
                        names.Add(name);
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
                {
                    // A process can exit while its name is being read.
                }
            }
        }
        return names;
    }
}
