using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;

namespace SnakeGame
{
    public class GameHub : Hub
    {
        // Sử dụng ConcurrentDictionary để lưu phòng và người chơi
        public static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, PlayerInfo>> Rooms
            = new ConcurrentDictionary<string, ConcurrentDictionary<string, PlayerInfo>>();

        // Tạo phòng mới
        public async Task CreateRoom(string roomCode, string playerId, string playerName)
        {
            Console.WriteLine($"[CreateRoom] roomCode={roomCode}, playerId={playerId}, playerName={playerName}");

            // Kiểm tra phòng đã tồn tại chưa
            if (!Rooms.ContainsKey(roomCode))
            {
                var newRoom = new ConcurrentDictionary<string, PlayerInfo>();
                var player = new PlayerInfo
                {
                    Id = playerId,
                    Name = playerName,
                    ConnectionId = Context.ConnectionId
                };
                newRoom[playerId] = player;
                Rooms[roomCode] = newRoom;

                await Groups.AddToGroupAsync(Context.ConnectionId, roomCode);
                await Clients.Group(roomCode).SendAsync("RoomPlayers", newRoom.Values);
                Console.WriteLine($"Room {roomCode} created successfully.");
            }
            else
            {
                Console.WriteLine($"Room {roomCode} already exists.");
                await Clients.Caller.SendAsync("Error", "Phòng đã tồn tại");
            }
        }

        // Vào phòng
        public async Task JoinRoom(string roomCode, string playerId, string playerName)
        {
            Console.WriteLine($"[JoinRoom] roomCode={roomCode}, playerId={playerId}, playerName={playerName}");

            if (Rooms.TryGetValue(roomCode, out var players))
            {
                // Nếu người chơi đã có trong phòng (reconnect), cập nhật connectionId
                if (players.ContainsKey(playerId))
                {
                    players[playerId].ConnectionId = Context.ConnectionId;
                }
                else
                {
                    var player = new PlayerInfo
                    {
                        Id = playerId,
                        Name = playerName,
                        ConnectionId = Context.ConnectionId
                    };
                    players[playerId] = player;
                }

                await Groups.AddToGroupAsync(Context.ConnectionId, roomCode);
                await Clients.Group(roomCode).SendAsync("RoomPlayers", players.Values);
                Console.WriteLine($"Player {playerId} joined room {roomCode}.");
            }
            else
            {
                Console.WriteLine($"Room {roomCode} does not exist.");
                await Clients.Caller.SendAsync("Error", "Phòng không tồn tại");
            }
        }

        // Cập nhật vị trí người chơi
        public async Task UpdatePlayer(string roomCode, string playerId, PlayerInfo updatedInfo)
        {
            if (Rooms.TryGetValue(roomCode, out var players) && players.ContainsKey(playerId))
            {
                var player = players[playerId];
                player.X = updatedInfo.X;
                player.Y = updatedInfo.Y;
                player.Score = updatedInfo.Score;
                player.BodyJson = updatedInfo.BodyJson;

                await Clients.Group(roomCode).SendAsync("RoomPlayers", players.Values);
            }
        }

        // Xử lý ngắt kết nối
        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            Console.WriteLine($"Client disconnected: {Context.ConnectionId}");

            foreach (var room in Rooms)
            {
                var playerEntry = room.Value.FirstOrDefault(x => x.Value.ConnectionId == Context.ConnectionId);
                if (playerEntry.Key != null)
                {
                    if (room.Value.TryRemove(playerEntry.Key, out _))
                    {
                        Console.WriteLine($"Player {playerEntry.Key} removed from room {room.Key}");
                        if (room.Value.IsEmpty)
                        {
                            Rooms.TryRemove(room.Key, out _);
                            Console.WriteLine($"Room {room.Key} removed (empty)");
                        }
                        else
                        {
                            await Clients.Group(room.Key).SendAsync("RoomPlayers", room.Value.Values);
                        }
                    }
                    break;
                }
            }

            await base.OnDisconnectedAsync(exception);
        }
    }

    public class PlayerInfo
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public double Score { get; set; }
        public string BodyJson { get; set; } = string.Empty;
        public string ConnectionId { get; set; } = string.Empty;
    }
}