namespace Ankilingo.Models.Helpers.Dtos;

public record HelperDto(string Id, bool CanBeMuted, HelperStateDto[] States, bool ShowOnce = false);
