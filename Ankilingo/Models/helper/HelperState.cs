namespace Ankilingo.Models.helper;

public record HelperState(SpriteType Sprite, string Text, HelperButton[] Buttons, HelperState[] Children);
