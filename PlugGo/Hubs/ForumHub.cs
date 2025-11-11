using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Text.RegularExpressions;

namespace PlugGo.Hubs
{
    [Authorize]
    public class ForumHub : Hub
    {
        public override async Task OnConnectedAsync()
        {
            var topicId = Context.GetHttpContext()!.Request.Query["topicId"].ToString();
            if (!string.IsNullOrWhiteSpace(topicId))
                await Groups.AddToGroupAsync(Context.ConnectionId, $"topic-{topicId}");
            await base.OnConnectedAsync();
        }


        public Task JoinTopic(string topicId) => Groups.AddToGroupAsync(Context.ConnectionId, $"topic-{topicId}");
        public Task BroadcastNewPost(string topicId) => Clients.Group($"topic-{topicId}").SendAsync("NewPost");
        public Task BroadcastEdit(long postId, string topicId) => Clients.Group($"topic-{topicId}").SendAsync("PostEdited", postId);
        public Task BroadcastDelete(long postId, string topicId) => Clients.Group($"topic-{topicId}").SendAsync("PostDeleted", postId);
        public Task Typing(string topicId, string displayName) => Clients.OthersInGroup($"topic-{topicId}").SendAsync("Typing", displayName);
    }
}
