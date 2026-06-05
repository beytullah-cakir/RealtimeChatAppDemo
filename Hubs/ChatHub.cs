using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using RealTimeChatApp.Data;
using RealTimeChatApp.Models;

namespace RealTimeChatApp.Hubs
{
    public class ChatHub(ApplicationDbContext context) : Hub
    {

        private readonly ApplicationDbContext _context=context;


        //genel kullanıcılara mesaj gönderme
        public async Task SendMessage(string user, string message)
        {
            await Clients.All.SendAsync("ReceiveMessage", user, message);
        }

        public async Task UserTyping(string user)
        {
            await Clients.Others.SendAsync("UserTyping", user);
        }


        //özel gruba mesaj gönderme
        private static Dictionary<string,string> _onlineUsers=new Dictionary<string,string>();
        public async Task JoinRoom(string roomName, string userName)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, roomName);

            // 1. Önce en güncel 20 mesajı "ters" sırada çekiyoruz (Take için şart)
            var history = await _context.Messages
                .Where(x => x.Room == roomName)
                .OrderByDescending(x => x.Timestamp)
                .Take(20)
                .ToListAsync(); // Burada listeyi belleğe aldık

            history = history.OrderBy(x => x.Timestamp).ToList();

            _onlineUsers[Context.ConnectionId] = userName;

            foreach (var msg in history)
            {
                // Sadece katılan kişiye geçmişi gönder
                await Clients.Caller.SendAsync("ReceiveMessage", msg.User, msg.Message);
            }

            // Odaya katılım bilgisini herkese duyur
            await Clients.Group(roomName).SendAsync("ReceiveMessage", "Sistem", $"{userName} odaya katıldı");

            await Clients.Group(roomName).SendAsync("UpdateUserList", _onlineUsers.Values.ToList());
        }

        public override async Task OnDisconnectedAsync(Exception? ex)//eğer gruptaki kullanıcının bağlantısı koparsa onu listeden çıkarır
        {
            if(_onlineUsers.ContainsKey(Context.ConnectionId)) _onlineUsers.Remove(Context.ConnectionId);

            await base.OnDisconnectedAsync(ex);
        }

        public async Task SendMessageToGroup(string message,string roomName,string user)// gruptaki kullanıcılara mesaj gönderme
        {
            var item = new ChatMessage
            {
                User = user,
                Message = message,
                Room = roomName,
                Timestamp = DateTime.Now
            };  
            await _context.AddAsync(item);
            await _context.SaveChangesAsync();


            await Clients.Group(roomName).SendAsync("ReceiveMessage", user, message);
        }


    }
}
