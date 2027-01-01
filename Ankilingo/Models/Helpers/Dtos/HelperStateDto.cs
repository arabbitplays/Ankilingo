using Ankilingo.Models.Helpers.Sprites;

namespace Ankilingo.Models.Helpers.Dtos;

public record HelperStateDto(
    SpriteType Sprite,
    string Text,
    ButtonDto[] Buttons,
    HelperStateDto[]? Children = null);
