using System.Text.Json.Serialization;
using TradeTrace.Api.Contracts;
using TradeTrace.Api.Services;
using TradeTrace.Core.Models;
using TradeTrace.Core.Services;
using TradeTrace.Infrastructure.Parsing;
using TradeTrace.Infrastructure.Protocols.Fix.Mapping;
using TradeTrace.Infrastructure.Protocols.Fix.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<OrderProcessorStore>();
builder.Services.AddSingleton<FixParser>();
builder.Services.AddSingleton<FixExecutionReportMapper>();

builder.Services.AddSingleton<AnomalyDetectionService>();
builder.Services.AddSingleton<AnomalyRegistry>();
builder.Services.AddSingleton<OrderInvestigationService>();
builder.Services.AddSingleton<FixSessionSequenceTracker>();

// JSON enum values will be serialized as strings.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Swagger configuration.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Swagger UI.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Health check.
app.MapGet("/api/health", () =>
    {
        return Results.Ok(new { Status = "Healthy", Application = "TradeTrace.Api" });
    })
    .WithTags("Health")
    .WithSummary("Check API health");

// Create order.
app.MapPost("/api/orders", (CreateOrderRequest request, OrderProcessorStore store) =>
    {
        if (
            string.IsNullOrWhiteSpace(request.OrderId)
            || string.IsNullOrWhiteSpace(request.ClientOrderId)
            || string.IsNullOrWhiteSpace(request.Symbol)
        )
        {
            return Results.BadRequest(
                new { Error = "OrderId, ClientOrderId and Symbol are required." }
            );
        }

        if (request.Quantity <= 0)
        {
            return Results.BadRequest(new { Error = "Order quantity must be greater than zero." });
        }

        if (!Enum.IsDefined(request.Side))
        {
            return Results.BadRequest(new { Error = "Invalid order side." });
        }

        var now = DateTimeOffset.UtcNow;

        var order = new Order(
            request.OrderId,
            request.ClientOrderId,
            request.Symbol,
            request.Side,
            request.Quantity,
            OrderStatus.New,
            0m,
            null,
            now,
            now
        );

        if (!store.TryCreate(order))
        {
            return Results.Conflict(new { Error = $"Order {request.OrderId} already exists." });
        }

        return Results.Created($"/api/orders/{order.OrderId}", order);
    })
    .WithTags("Orders")
    .WithSummary("Create a new order");

// Get order.
app.MapGet("/api/orders/{orderId}", (string orderId, OrderProcessorStore store) =>
    {
        if (!store.TryGet(orderId, out var processor) || processor is null)
        {
            return Results.NotFound(new { Error = $"Order {orderId} was not found." });
        }

        var snapshot = processor.GetSnapshot();

        return Results.Ok(snapshot.Order);
    })
    .WithTags("Orders")
    .WithSummary("Get order details");

// Process execution report.
app.MapPost(
        "/api/orders/{orderId}/executions",
        (string orderId, ProcessExecutionRequest request, OrderProcessorStore store) =>
        {
            if (!store.TryGet(orderId, out var processor) || processor is null)
            {
                return Results.NotFound(new { Error = $"Order {orderId} was not found." });
            }

            if (string.IsNullOrWhiteSpace(request.EventId))
            {
                return Results.BadRequest(new { Error = "EventId is required." });
            }

            if (!Enum.IsDefined(request.ExecutionType))
            {
                return Results.BadRequest(new { Error = "Invalid execution type." });
            }

            // Status is a placeholder here.
            // Reconciliation derives actual order status from the ledger.
            var orderEvent = new OrderEvent(
                request.EventId,
                orderId,
                OrderStatus.Unknown,
                request.OccurredAt,
                request.CumulativeFilledQuantity,
                request.AverageFillPrice,
                request.Reason,
                request.ExecutionType,
                request.ExecutionReferenceId,
                request.LastQuantity,
                request.LastPrice
            );

            var result = processor.Process(orderEvent);

            if (!result.Success)
            {
                return Results.BadRequest(new { Error = result.Error });
            }

            var snapshot = processor.GetSnapshot();

            return Results.Ok(
                new
                {
                    Message = "Execution reconciled successfully.",
                    Order = snapshot.Order,
                    Executions = snapshot.Executions,
                    TotalFilledQuantity = snapshot.TotalFilledQuantity,
                    AverageFillPrice = snapshot.AverageFillPrice,
                }
            );
        }
    )
    .WithTags("Executions")
    .WithSummary("Process a FIX execution report");

// Process raw FIX Execution Report.
app.MapPost(
        "/api/fix/execution-reports",
        (
            RawFixExecutionReportRequest request,
            FixParser parser,
            FixExecutionReportMapper mapper,
            OrderProcessorStore store,
            FixSessionSequenceTracker sequenceTracker
        ) =>
        {
            if (string.IsNullOrWhiteSpace(request.RawMessage))
            {
                return Results.BadRequest(new { Error = "Raw FIX message is required." });
            }

            // Step 1: Parse raw FIX message.
            var parseResult = parser.Parse(request.RawMessage);

            if (!parseResult.Success || parseResult.Message is null)
            {
                return Results.BadRequest(new { Error = parseResult.Error });
            }

            var fixMessage = parseResult.Message;

            // Step 2: Validate FIX session sequence.
            var sequenceResult = sequenceTracker.Check(fixMessage);

            if (!sequenceResult.IsAccepted)
            {
                return Results.Conflict(
                    new
                    {
                        Error = sequenceResult.Status.ToString(),
                        ExpectedSequenceNumber = sequenceResult.ExpectedSequenceNumber,
                        ReceivedSequenceNumber = sequenceResult.ReceivedSequenceNumber,
                        MissingFrom = sequenceResult.MissingFrom,
                        MissingTo = sequenceResult.MissingTo,
                    }
                );
            }

            // Step 3: Map FIX Execution Report to OrderEvent.
            var mappingResult = mapper.Map(fixMessage);

            if (!mappingResult.Success || mappingResult.OrderEvent is null)
            {
                return Results.BadRequest(new { Error = mappingResult.Error });
            }

            var orderEvent = mappingResult.OrderEvent;

            // Step 4: Find the order processor.
            if (!store.TryGet(orderEvent.OrderId, out var processor) || processor is null)
            {
                return Results.NotFound(
                    new { Error = $"Order {orderEvent.OrderId} was not found." }
                );
            }

            // Step 5: Reconcile execution.
            var result = processor.Process(orderEvent);

            if (!result.Success)
            {
                return Results.BadRequest(new { Error = result.Error });
            }

            var snapshot = processor.GetSnapshot();

            // Step 6: Return updated order, ledger and sequence details.
            return Results.Ok(
                new
                {
                    Message = "FIX Execution Report processed successfully.",

                    SequenceStatus = sequenceResult.Status.ToString(),
                    SequenceNumber = sequenceResult.ReceivedSequenceNumber,

                    Order = snapshot.Order,
                    Executions = snapshot.Executions,
                    TotalFilledQuantity = snapshot.TotalFilledQuantity,
                    AverageFillPrice = snapshot.AverageFillPrice,
                }
            );
        }
    )
    .WithTags("FIX")
    .WithSummary("Parse and process a raw FIX Execution Report");

// Get execution history.
app.MapGet("/api/orders/{orderId}/executions", (string orderId, OrderProcessorStore store) =>
    {
        if (!store.TryGet(orderId, out var processor) || processor is null)
        {
            return Results.NotFound(new { Error = $"Order {orderId} was not found." });
        }

        var snapshot = processor.GetSnapshot();

        return Results.Ok(snapshot.Executions);
    })
    .WithTags("Executions")
    .WithSummary("Get execution history");

// Get order investigation report.
app.MapGet(
        "/api/orders/{orderId}/investigation",
        (
            string orderId,
            OrderProcessorStore store,
            OrderInvestigationService investigationService
        ) =>
        {
            if (!store.TryGet(orderId, out var processor) || processor is null)
            {
                return Results.NotFound(new { Error = $"Order {orderId} was not found." });
            }

            var snapshot = processor.GetSnapshot();

            var report = investigationService.CreateReport(snapshot.Lifecycle);

            return Results.Ok(report);
        }
    )
    .WithTags("Investigation")
    .WithSummary("Get order investigation report");

app.Run();

public partial class Program { }
