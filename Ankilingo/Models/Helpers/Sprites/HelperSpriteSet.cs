using System;
using System.IO;

namespace Ankilingo.Models.Helpers.Sprites;

public class HelperSpriteSet : SpriteSet
{
    public const string DefaultName = "WhiteCat";

    private readonly string _dirPath;

    public HelperSpriteSet() : this(DefaultName)
    {
    }

    public HelperSpriteSet(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Sprite set name cannot be empty.", nameof(name));

        Name = name.Trim();
        _dirPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Helper", Name);
    }

    public string Name { get; }

    public override string GetSpritePath(SpriteType type)
    {
        return type switch
        {
            SpriteType.NEUTRAL => Path.Combine(_dirPath, "Neutral.png"),
            SpriteType.LOVE => Path.Combine(_dirPath, "Love.png"),
            SpriteType.COOL => Path.Combine(_dirPath, "Cool.png"),
            SpriteType.SMILE => Path.Combine(_dirPath, "Smile.png"),
            SpriteType.XD => Path.Combine(_dirPath, "xD.png"),
            SpriteType.SAD => Path.Combine(_dirPath, "Sad.png"),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };
    }
}
