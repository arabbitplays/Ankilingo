using System;
using System.IO;

namespace Ankilingo.Models.helper.sprites;

public class CatSpriteSet : SpriteSet
{
    private static readonly string DirPath =
        Path.Combine(AppContext.BaseDirectory, "Assets", "Helper", "White");

    public override string GetSpritePath(SpriteType type)
    {
        return type switch
        {
            SpriteType.NEUTRAL => Path.Combine(DirPath, "Cat_Neutral.png"),
            SpriteType.LOVE => Path.Combine(DirPath, "Cat_Love.png"),
            SpriteType.COOL => Path.Combine(DirPath, "Cat_Cool.png"),
            SpriteType.SMILE => Path.Combine(DirPath, "Cat_Smile.png"),
            SpriteType.XD => Path.Combine(DirPath, "Cat_xD.png"),
            SpriteType.SAD => Path.Combine(DirPath, "Cat_Sad.png"),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };
    }
}
