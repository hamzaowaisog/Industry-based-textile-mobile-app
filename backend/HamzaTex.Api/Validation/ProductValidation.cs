using System.Data;
using FluentValidation;
using HamzaTex.Api.Services.ViewModel;

namespace HamzaTex.Api.Validation;

public sealed class ProductCreateViewModelValidation : AbstractValidator<ProductCreateViewModel>
{
    public ProductCreateViewModelValidation()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("Name is required")
            .MaximumLength(255)
            .WithMessage("Name is Name must be less than 255 characters");
        // NotNull (not NotEmpty): FluentValidation treats 0 as empty for numerics.
        RuleFor(x => x.Quantity)
            .NotNull()
            .WithMessage("Quantity is required")
            .GreaterThanOrEqualTo(0)
            .WithMessage("Quantity cannot be negative");
        RuleFor(x => x.Sku)
            .NotEmpty()
            .WithMessage("SKU is required")
            .MaximumLength(255)
            .WithMessage("SKU is SKU must be less than 255 characters");
        RuleFor(x => x.UnitId)
            .GreaterThan(0)
            .WithMessage("Unit is required");
        RuleFor(x => x.DefaultCost)
            .NotEmpty()
            .WithMessage("Default cost is required")
            .GreaterThan(0)
            .WithMessage("Default cost must be greater than 0");
        RuleFor(x => x.DefaultPrice)
            .NotEmpty()
            .WithMessage("Default price is required")
            .GreaterThan(0)
            .WithMessage("Default price must be greater than 0");
        RuleFor(x => x.ReorderLevel)
            .NotNull()
            .WithMessage("Reorder level is required")
            .GreaterThanOrEqualTo(0)
            .WithMessage("Reorder level cannot be negative");
    }
}

public sealed class ProductUpdateViewModelValidation : AbstractValidator<ProductUpdateViewModel>
{
    public ProductUpdateViewModelValidation()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("Name is required")
            .MaximumLength(255)
            .WithMessage("Name is Name must be less than 255 characters");
        RuleFor(x => x.Sku)
            .NotEmpty()
            .WithMessage("SKU is required")
            .MaximumLength(255)
            .WithMessage("SKU is SKU must be less than 255 characters");
        RuleFor(x => x.UnitId)
            .GreaterThan(0)
            .WithMessage("Unit is required");
        RuleFor(x => x.DefaultCost)
            .NotEmpty()
            .WithMessage("Default cost is required")
            .GreaterThan(0)
            .WithMessage("Default cost must be greater than 0");
        RuleFor(x => x.DefaultPrice)
            .NotEmpty()
            .WithMessage("Default price is required")
            .GreaterThan(0)
            .WithMessage("Default price must be greater than 0");
        RuleFor(x => x.Quantity)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Quantity cannot be negative.")
            .When(x => x.Quantity.HasValue);
        RuleFor(x => x.ReorderLevel)
            .NotNull()
            .WithMessage("Reorder level is required")
            .GreaterThanOrEqualTo(0)
            .WithMessage("Reorder level cannot be negative");
    }
}
