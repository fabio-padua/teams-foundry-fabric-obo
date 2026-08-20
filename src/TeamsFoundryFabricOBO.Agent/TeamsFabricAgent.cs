using Microsoft.Agents.Builder;
using Microsoft.Agents.Builder.App;
using Microsoft.Agents.Builder.State;
using Microsoft.Agents.Builder.UserAuth;
using Microsoft.Agents.Core.Models;
using TeamsFoundryFabricOBO.Application;

namespace TeamsFoundryFabricOBO.Agent;

public sealed class TeamsFabricAgent : AgentApplication
{
    private const string FabricAuthorizationHandler = "fabric";
    private readonly IFoundryAgentService _foundry;
    private readonly ILogger<TeamsFabricAgent> _logger;

    public TeamsFabricAgent(
        AgentApplicationOptions options,
        IFoundryAgentService foundry,
        ILogger<TeamsFabricAgent> logger)
        : base(options)
    {
        _foundry = foundry;
        _logger = logger;

        OnConversationUpdate(
            ConversationUpdateEvents.MembersAdded,
            WelcomeAsync);
        OnMessage(
            "/signout",
            SignOutAsync,
            rank: RouteRank.First);
        OnActivity(
            ActivityTypes.Message,
            HandleMessageAsync,
            rank: RouteRank.Last,
            autoSignInHandlers: [FabricAuthorizationHandler]);

        UserAuthorization.OnUserSignInFailure(HandleSignInFailureAsync);
    }

    private static async Task WelcomeAsync(
        ITurnContext turnContext,
        ITurnState turnState,
        CancellationToken cancellationToken)
    {
        foreach (ChannelAccount member in turnContext.Activity.MembersAdded)
        {
            if (member.Id == turnContext.Activity.Recipient.Id)
            {
                continue;
            }

            await turnContext.SendActivityAsync(
                MessageFactory.Text(
                    "Ask a sales question. I will use Foundry to select an approved function, " +
                    "then query Fabric with your delegated identity. Use `/signout` to clear consent."),
                cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task SignOutAsync(
        ITurnContext turnContext,
        ITurnState turnState,
        CancellationToken cancellationToken)
    {
        await UserAuthorization.SignOutUserAsync(
            turnContext,
            turnState,
            FabricAuthorizationHandler,
            cancellationToken).ConfigureAwait(false);

        await turnContext.SendActivityAsync(
            "You have been signed out.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleMessageAsync(
        ITurnContext turnContext,
        ITurnState turnState,
        CancellationToken cancellationToken)
    {
        string prompt = turnContext.Activity.Text?.Trim() ?? string.Empty;
        if (!string.Equals(
                turnContext.Activity.Conversation.ConversationType,
                "personal",
                StringComparison.OrdinalIgnoreCase))
        {
            await turnContext.SendActivityAsync(
                "For data privacy, Fabric queries are available only in a personal chat with this bot.",
                cancellationToken: cancellationToken).ConfigureAwait(false);
            return;
        }

        if (string.IsNullOrWhiteSpace(prompt))
        {
            await turnContext.SendActivityAsync(
                "Send a text question about the approved sales dataset.",
                cancellationToken: cancellationToken).ConfigureAwait(false);
            return;
        }

        string sqlAccessToken = await UserAuthorization.GetTurnTokenAsync(
            turnContext,
            FabricAuthorizationHandler).ConfigureAwait(false);

        string userKey =
            turnContext.Activity.From.AadObjectId ??
            turnContext.Activity.From.Id ??
            throw new InvalidOperationException("The authenticated Teams activity has no user identifier.");
        string correlationId = turnContext.Activity.Id ?? Guid.NewGuid().ToString("N");

        try
        {
            var request = new AgentRequest(
                prompt,
                correlationId,
                new DelegatedUserSqlContext(sqlAccessToken, userKey));

            AgentReply reply = await _foundry.RunAsync(
                request,
                cancellationToken).ConfigureAwait(false);

            await turnContext.SendActivityAsync(
                MessageFactory.Text(TeamsResponseFormatter.Format(reply.Text)),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TimeoutException exception)
        {
            _logger.LogWarning(
                exception,
                "Foundry request timed out. CorrelationId={CorrelationId}",
                correlationId);
            await turnContext.SendActivityAsync(
                "The request timed out before the data query completed. Please try again.",
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Agent request failed. CorrelationId={CorrelationId}",
                correlationId);
            await turnContext.SendActivityAsync(
                "The request could not be completed. Contact the service owner with correlation ID " +
                $"`{correlationId}`.",
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task HandleSignInFailureAsync(
        ITurnContext turnContext,
        ITurnState turnState,
        string handlerName,
        SignInResponse response,
        IActivity initiatingActivity,
        CancellationToken cancellationToken)
    {
        await turnContext.SendActivityAsync(
            "Sign-in or delegated consent failed. Retry the request or contact your administrator.",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
