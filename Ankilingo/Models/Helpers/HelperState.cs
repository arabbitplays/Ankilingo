using Ankilingo.Models.Helpers.Buttons;
using Ankilingo.Models.Helpers.Sprites;

namespace Ankilingo.Models.Helpers;

public record HelperState(SpriteType Sprite, string Text, HelperButton[] Buttons, HelperState[] Children);
