using System;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

class Say {
    static int Main(string[] args) {
        string line = string.Join(" ", args).Trim();
        if (line.Length < 1 || line.Length > 240 || line.Contains("\n") || line.Contains("\r")) {
            Console.Error.WriteLine("Usage: say.exe \"One short line, up to 240 characters.\"");
            return 2;
        }
        string pipe = "SideMic-" + WindowsIdentity.GetCurrent().User.Value;
        try {
            using (var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut,
                    PipeOptions.None, TokenImpersonationLevel.Identification)) {
                client.Connect(1500);
                var writer = new StreamWriter(client, new UTF8Encoding(false));
                writer.WriteLine(line);
                writer.Flush();
                string reply = new StreamReader(client).ReadLine();
                Console.WriteLine(reply);
                return reply == "Accepted" ? 0 : 1;
            }
        } catch (IOException) {
            Console.Error.WriteLine("SideMic disconnected.");
        } catch (TimeoutException) {
            Console.Error.WriteLine("Start the mix and enable Agent access in SideMic first.");
        }
        return 1;
    }
}
