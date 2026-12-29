using Ankilingo.Models.helper.buttons;

namespace Ankilingo.Models.helper;

public record ButtonDto(string Text, ButtonType Type, string? TargetId = null);
