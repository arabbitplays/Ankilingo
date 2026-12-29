using System;

namespace Ankilingo.Models.helper;

public class HelperButton
{
    public string Text { get; }
    public buttons.ButtonType Type { get; }
    private readonly Action _onClick;

    public HelperButton(string text, buttons.ButtonType type, Action onClick)
    {
        Text = text;
        Type = type;
        _onClick = onClick;
    }

    public void Click() => _onClick();
}
