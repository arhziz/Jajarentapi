using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace JajaRent.Api.Hosting;

public sealed class EnumBindingProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        var type = Nullable.GetUnderlyingType(context.Metadata.ModelType)
            ?? context.Metadata.ModelType;
        return type.IsEnum ? new EnumBinder(type) : null;
    }

    private sealed class EnumBinder(Type type) : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext context)
        {
            var value = context.ValueProvider.GetValue(context.ModelName);
            if (value == ValueProviderResult.None)
                return Task.CompletedTask;
            context.ModelState.SetModelValue(context.ModelName, value);
            var text = value.FirstValue;
            var name = Enum.GetNames(type)
                .FirstOrDefault(n =>
                    string.Equals(n, text?.Replace("_", ""), StringComparison.OrdinalIgnoreCase)
                );
            if (name == null)
                context.ModelState.TryAddModelError(context.ModelName, "Unknown enum value.");
            else
                context.Result = ModelBindingResult.Success(Enum.Parse(type, name));
            return Task.CompletedTask;
        }
    }
}
