namespace Ankilingo.Models.helper;

public record HelperDto(string Id, bool CanBeMuted, HelperStateDto[] States, bool ShowOnce = false);
