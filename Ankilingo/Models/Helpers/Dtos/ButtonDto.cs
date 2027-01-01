using Ankilingo.Models.Helpers.Buttons;

namespace Ankilingo.Models.Helpers.Dtos;

public record ButtonDto(string Text, ButtonType Type, string? TargetId = null);
