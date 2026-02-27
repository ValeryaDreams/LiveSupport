using System.Collections.Concurrent;

namespace Server.Presence
{
        public class PresenceTracker
        {
                private readonly ConcurrentDictionary<string, HashSet<string>> _online = new();

                private readonly object _lock = new();

                public bool UserConnected(string userId, string connectionId)
                {
                        lock (_lock)
                        {
                                var connections = _online.GetOrAdd(userId, new HashSet<string>());
                                var wasOnline = connections.Count > 0;

                                connections.Add(connectionId);

                                return !wasOnline;
                        }
                }

                public bool UserDisconnecting(string userId, string connectionId)
                {
                        lock (_lock)
                        {
                                if (!_online.TryGetValue(userId, out var connections))
                                {
                                        return false;
                                }

                                connections.Remove(connectionId);

                                if (connections.Count == 0)
                                {
                                        _online.TryRemove(userId, out _);

                                        return true;
                                }
                                return false;
                        }
                }

                public IReadOnlyCollection<string> GetOnlineUsers()
                {
                        return _online.Keys.ToList();
                }
        }
}