// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;

namespace FreeformHelper.Tests.TestInfrastructure;

/// <summary>Records the order of one property's notifications and of the ones that follow it.</summary>
internal static class PropertyNotificationTrace
{
    /// <summary>
    /// "?" is PropertyChanging and "!" is PropertyChanged. The value of <paramref name="name"/> shows whether the
    /// write already happened. <paramref name="followed"/> names the other notifications to keep.
    /// </summary>
    internal static List<string> Record<T>(T source, string name, Func<object?> value,
        IReadOnlyCollection<string> followed, Func<string, string>? suffix = null)
        where T : INotifyPropertyChanging, INotifyPropertyChanged
    {
        var trace = new List<string>();
        void Add(string mark, string? changed)
        {
            if (changed == name)
            {
                trace.Add($"{mark}value={value()}");
            }
            else if (followed.Contains(changed))
            {
                trace.Add($"{mark}{changed}{suffix?.Invoke(changed!)}");
            }
        }

        source.PropertyChanging += (_, args) => Add("?", args.PropertyName);
        source.PropertyChanged += (_, args) => Add("!", args.PropertyName);
        return trace;
    }
}
