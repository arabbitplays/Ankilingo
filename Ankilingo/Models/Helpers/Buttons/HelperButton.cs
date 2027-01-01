using System;

namespace Ankilingo.Models.Helpers.Buttons;

public class HelperButton
{
    public string Text { get; }
    public ButtonType Type { get; }
    private readonly Action _onClick;

    public HelperButton(string text, ButtonType type, Action onClick)
    {
        Text = text;
        Type = type;
        _onClick = onClick;
    }

    public void Click() => _onClick();
}
