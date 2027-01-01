using System;
using System.Linq;
using Ankilingo.Models.Helpers.Buttons;
using Ankilingo.Models.Helpers.Dtos;

namespace Ankilingo.Models.Helpers;

public class HelperFactory
{
    private readonly Lazy<HelperService> _helperService;

    public HelperFactory(Lazy<HelperService> helperService)
    {
        _helperService = helperService;
    }

    public Helper CreateHelper(HelperDto dto)
    {
        return new Helper(
            dto.Id,
            dto.CanBeMuted,
            dto.ShowOnce,
            () => _helperService.Value.MuteHelper(dto.Id),
            helper => (dto.States ?? []).Select(root => BuildState(helper, root)));
    }

    private HelperState BuildState(Helper helper, HelperStateDto dto)
    {
        var buttons = (dto.Buttons ?? []).Select(b => CreateButton(helper, b)).ToArray();
        var children = (dto.Children ?? [])
            .Select(child => BuildState(helper, child))
            .ToArray();
        return new HelperState(dto.Sprite, dto.Text, buttons, children);
    }

    private HelperButton CreateButton(Helper helper, ButtonDto dto)
    {
        Action onClick = dto.Type switch
        {
            ButtonType.NEXT_STATE => helper.NextState,
            ButtonType.PREV_STATE => helper.PrevState,
            ButtonType.CLOSE => helper.Close,
            ButtonType.CLOSE_WINDOW => helper.Close,
            ButtonType.SHOW => () =>
            {
                if (!string.IsNullOrEmpty(dto.TargetId))
                    _helperService.Value.ShowNext(dto.TargetId);
                helper.Close();
            },
            ButtonType.MUTE => () =>
            {
                _helperService.Value.MuteHelper(helper.Id);
                helper.Close();
            },
            _ => throw new ArgumentOutOfRangeException(nameof(dto), dto.Type, "Unknown ButtonType"),
        };
        return new HelperButton(dto.Text, dto.Type, onClick);
    }
}
