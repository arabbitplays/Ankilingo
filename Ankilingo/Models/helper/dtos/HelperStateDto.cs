namespace Ankilingo.Models.helper;

public record HelperStateDto(
    SpriteType Sprite,
    string Text,
    ButtonDto[] Buttons,
    HelperStateDto[]? Children = null);
