using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Windows.Threading;

namespace SideMic {
    // One local client, one line, no backlog. Kill the endpoint on disarm.
    sealed class Agent : IDisposable {
        readonly NamedPipeServerStream server;
        volatile bool disposed;
        public Agent(Dispatcher dispatcher, Func<string,string> submit) {
            SecurityIdentifier sid = WindowsIdentity.GetCurrent().User;
            var acl = new PipeSecurity();
            acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
                PipeAccessRights.FullControl, AccessControlType.Deny));
            acl.AddAccessRule(new PipeAccessRule(sid, PipeAccessRights.FullControl, AccessControlType.Allow));
            server = new NamedPipeServerStream("SideMic-" + sid.Value, PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 1024, 1024, acl);
            var thread = new Thread(() => Listen(dispatcher, submit)) { IsBackground = true };
            thread.Start();
        }
        void Listen(Dispatcher dispatcher, Func<string,string> submit) {
            while (!disposed) {
                try {
                    server.WaitForConnection();
                    var input = new StreamReader(server);
                    var line = new System.Text.StringBuilder();
                    while (line.Length <= Speech.MaxChars) {
                        int c = input.Read();
                        if (c < 0 || c == '\n') break;
                        if (c != '\r') line.Append((char)c);
                    }
                    string answer = dispatcher.Invoke(new Func<string>(() =>
                        disposed ? "Disabled" : submit(line.ToString())));
                    var output = new StreamWriter(server);
                    output.WriteLine(answer);
                    output.Flush();
                } catch (IOException) {
                } catch (InvalidOperationException) { return; }
                catch (OperationCanceledException) { return; }
                finally {
                    try { if (!disposed && server.IsConnected) server.Disconnect(); }
                    catch (IOException) { }
                    catch (InvalidOperationException) { }
                }
            }
        }
        public void Dispose() { disposed = true; server.Dispose(); }
    }
}
