using FluentValidation;

namespace CrateSync.Platform.Finance.Application.Receivables.RecordCustomerPayment;

internal sealed class RecordCustomerPaymentCommandValidator
    : AbstractValidator<RecordCustomerPaymentCommand>
{
    public RecordCustomerPaymentCommandValidator()
    {
        RuleFor(x => x.CustomerInvoiceId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0)
            .LessThanOrEqualTo(9999999999999999.99m)
            .Must(amount => decimal.Round(amount, 2) == amount);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.Reference).NotEmpty().MaximumLength(100);
    }
}
