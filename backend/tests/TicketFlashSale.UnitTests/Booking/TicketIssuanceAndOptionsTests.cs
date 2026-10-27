using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Booking.Features.ConfirmOrder;
using TicketFlashSale.Modules.Booking.Features.GetMyTickets;
using TicketFlashSale.Modules.Booking.Features.GetOrderPaymentInfo;
using TicketFlashSale.Modules.Booking.Features.GetTicketById;
using TicketFlashSale.Modules.Booking.Features.MarkOrderRefunded;
using TicketFlashSale.Modules.Booking.Options;
using TicketFlashSale.Modules.Booking.Services;

namespace TicketFlashSale.UnitTests.Booking;

public class TicketIssuanceAndOptionsTests
{
    private const string SigningKey = "unit-test-ticket-qr-signing-key-at-least-32-chars!";

    [Fact]
    public void TicketCodeGenerator_ShouldMatchFormatAndAlphabet()
    {
        HashSet<string> generated = [];
        for (int i = 0; i < 100; i++)
        {
            string code = TicketCodeGenerator.Generate();
            code.Length.Should().Be(13);
            code.Should().StartWith("TFS-");
            code[8].Should().Be('-');

            string payloadChars = code[4..8] + code[9..13];
            payloadChars.ToCharArray().Should().OnlyContain(c => TicketCodeGenerator.Alphabet.Contains(c));
            generated.Add(code);
        }

        generated.Count.Should().Be(100);
    }

    [Fact]
    public void TicketQrSigner_SignAndVerify_ShouldBeDeterministicAndDetectTampering()
    {
        IOptions<BookingOptions> options = Microsoft.Extensions.Options.Options.Create(new BookingOptions
        {
            TicketSigningKey = SigningKey
        });
        TicketQrSigner signer = new(options);

        Guid ticketId = Guid.CreateVersion7();
        Guid eventId = Guid.CreateVersion7();
        Guid eventSeatId = Guid.CreateVersion7();
        string code = "TFS-AB23-CD45";

        string qr1 = signer.Sign(ticketId, code, eventId, eventSeatId);
        string qr2 = signer.Sign(ticketId, code, eventId, eventSeatId);

        qr1.Should().Be(qr2);
        qr1.Should().StartWith($"v1.{ticketId:N}.{code}.");
        signer.Verify(qr1, eventId, eventSeatId).Should().BeTrue();

        // Tamper signature, eventId, seatId
        string tamperedSig = qr1[..^1] + (qr1[^1] == 'A' ? 'B' : 'A');
        signer.Verify(tamperedSig, eventId, eventSeatId).Should().BeFalse();
        signer.Verify(qr1, Guid.CreateVersion7(), eventSeatId).Should().BeFalse();
        signer.Verify(qr1, eventId, Guid.CreateVersion7()).Should().BeFalse();
        signer.Verify("invalid.payload", eventId, eventSeatId).Should().BeFalse();
    }

    [Fact]
    public void BookingOptionsValidator_ShouldValidateSigningKeyAndScannerRanges()
    {
        BookingOptionsValidator validator = new();

        ValidateOptionsResult shortKey = validator.Validate(null, new BookingOptions
        {
            TicketSigningKey = "short-key"
        });
        shortKey.Failed.Should().BeTrue();

        ValidateOptionsResult badScanner = validator.Validate(null, new BookingOptions
        {
            TicketSigningKey = SigningKey,
            ExpirationScanner = new ExpirationScannerOptions
            {
                IntervalSeconds = 0,
                BatchSize = 2000,
                AdaptiveDrainDelayMs = -1,
                MaxConsecutiveBatches = 0
            }
        });
        badScanner.Failed.Should().BeTrue();
        badScanner.Failures.Should().HaveCount(4);

        ValidateOptionsResult valid = validator.Validate(null, new BookingOptions
        {
            TicketSigningKey = SigningKey
        });
        valid.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Order_StateGuards_ShouldEnforceMarkPaidRefundRequiredAndRefunded()
    {
        DateTimeOffset expiresAt = DateTimeOffset.UtcNow.AddMinutes(5);

        Order paidOrder = new(Guid.CreateVersion7(), Guid.CreateVersion7(), 100m, "USD", expiresAt);
        paidOrder.MarkPaid();
        paidOrder.Status.Should().Be(OrderStatus.Paid);
        Action doublePaid = () => paidOrder.MarkPaid();
        doublePaid.Should().Throw<InvalidOperationException>();

        Order expiredOrder = new(Guid.CreateVersion7(), Guid.CreateVersion7(), 100m, "USD", expiresAt);
        expiredOrder.MarkExpired();
        expiredOrder.MarkRefundRequired();
        expiredOrder.Status.Should().Be(OrderStatus.RefundRequired);
        expiredOrder.MarkRefunded();
        expiredOrder.Status.Should().Be(OrderStatus.Refunded);

        Order pendingOrder = new(Guid.CreateVersion7(), Guid.CreateVersion7(), 100m, "USD", expiresAt);
        Action invalidRefund = () => pendingOrder.MarkRefunded();
        invalidRefund.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Stage12BookingValidators_InvalidInputs_ShouldFail()
    {
        new ConfirmOrderCommandValidator().Validate(new ConfirmOrderCommand(Guid.Empty, Guid.Empty))
            .IsValid.Should().BeFalse();
        new GetOrderPaymentInfoQueryValidator().Validate(new GetOrderPaymentInfoQuery(Guid.Empty))
            .IsValid.Should().BeFalse();
        new MarkOrderRefundedCommandValidator().Validate(new MarkOrderRefundedCommand(Guid.Empty))
            .IsValid.Should().BeFalse();
        new GetMyTicketsQueryValidator().Validate(new GetMyTicketsQuery(Guid.Empty, Status: (TicketStatus)99))
            .IsValid.Should().BeFalse();
        new GetTicketByIdQueryValidator().Validate(new GetTicketByIdQuery(Guid.Empty, Guid.Empty))
            .IsValid.Should().BeFalse();
    }
}
