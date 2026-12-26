namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Collects a number field's steps and keystrokes so only the value they settle on is saved, once.</summary>
public sealed class SettingEdit
{
    private int _saved;
    private int? _edited;

    public int Shown => _edited ?? _saved;

    /// <summary>A saved value moved elsewhere (a reset to the defaults) drops an edit not taken yet.</summary>
    public void Receive(int saved)
    {
        if (saved == _saved)
            return;

        _saved = saved;
        _edited = null;
    }

    public void Edit(int value) => _edited = value;

    public int? TakeChange()
    {
        int? edited = _edited;
        _edited = null;
        if (edited is not { } value || value == _saved)
            return null;

        _saved = value;
        return value;
    }
}
