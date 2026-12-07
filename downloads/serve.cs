#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

if (args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine(
        """
        Usage: dotnet run serve.cs [options] [port]
        Serve files from the current directory over HTTP.
            -b, --bind ADDRESS       Bind address (default: localhost)
            -d, --directory PATH     Directory to serve (default: current directory)
                --content-type TYPE  Fallback MIME type (default: application/octet-stream)
            -H, --header NAME VALUE  Add a response header (repeatable)
            -h, --help               Show this help
        """
    );
    return;
}


string bindAddress = "localhost";
string directory = Environment.CurrentDirectory;
string fallbackContentType = "application/octet-stream";
int port = 8000;
List<KeyValuePair<string, string>> headers = new();
bool positionalPortSeen = false;

for (int i = 0; i < args.Length; i++)
{
    string argument = args[i];
    if (argument is "-b" or "--bind")
    {
        bindAddress = ReadValue(args, ref i, argument);
    }
    else if (argument is "-d" or "--directory")
    {
        directory = Path.GetFullPath(ReadValue(args, ref i, argument));
    }
    else if (argument == "--content-type")
    {
        fallbackContentType = ReadValue(args, ref i, argument);
    }
    else if (argument is "-H" or "--header")
    {
        string name = ReadValue(args, ref i, argument);
        string value = ReadValue(args, ref i, argument);
        headers.Add(new KeyValuePair<string, string>(name, value));
    }
    else if (!argument.StartsWith("-", StringComparison.Ordinal) && !positionalPortSeen &&
             int.TryParse(argument, out int parsedPort))
    {
        port = parsedPort;
        positionalPortSeen = true;
    }
    else
    {
        throw new ArgumentException($"Unknown or invalid argument: {argument}");
    }
}

if (port is < 1 or > 65535)
{
    Console.Error.WriteLine("Port must be between 1 and 65535.");
    return;
}

if (!Directory.Exists(directory))
{
    Console.Error.WriteLine($"Directory does not exist: {directory}");
    return;
}

string host = bindAddress is "0.0.0.0" or "*" ? "+" : bindAddress;
string uri = $"http://{host}:{port}/";
using HttpListener listener = new();
listener.Prefixes.Add(uri);
listener.Start();
Console.WriteLine($"Serving HTTP on {bindAddress} port {port} ({uri}) ...");
Console.WriteLine("Press Ctrl+C to stop.");

while (true)
{
    HttpListenerContext context = await listener.GetContextAsync();
    await HandleRequestAsync(context, directory, fallbackContentType, headers);
}

static string ReadValue(string[] arguments, ref int index, string option)
{
    if (++index >= arguments.Length)
    {
        throw new ArgumentException($"Missing value for {option}.");
    }

    return arguments[index];
}

static async Task HandleRequestAsync(HttpListenerContext context, string root, string fallbackContentType, List<KeyValuePair<string, string>> extraHeaders)
{
    HttpListenerRequest request = context.Request;
    string clientAddress = request.RemoteEndPoint?.Address.ToString() ?? "-";
    string requestLine = $"{request.HttpMethod} {request.RawUrl ?? "/"} HTTP/{request.ProtocolVersion}";
    try
    {
        await ProcessRequestAsync(context, root, fallbackContentType, extraHeaders);
    }
    finally
    {
        LogRequest(context.Response, clientAddress, requestLine);
    }
}

static async Task ProcessRequestAsync(HttpListenerContext context, string root, string fallbackContentType, List<KeyValuePair<string, string>> extraHeaders)
{
    HttpListenerRequest request = context.Request;
    HttpListenerResponse response = context.Response;
    foreach (KeyValuePair<string, string> header in extraHeaders)
    {
        response.Headers[header.Key] = header.Value;
    }

    if (request.HttpMethod is not ("GET" or "HEAD"))
    {
        response.StatusCode = (int)HttpStatusCode.MethodNotAllowed;
        response.Headers["Allow"] = "GET, HEAD";
        response.Close();
        return;
    }

    string relativePath;
    try
    {
        relativePath = Uri.UnescapeDataString(request.Url?.AbsolutePath ?? "/").TrimStart('/');
    }
    catch (UriFormatException)
    {
        response.StatusCode = (int)HttpStatusCode.BadRequest;
        response.Close();
        return;
    }

    string path = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
    string rootWithSeparator = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
    if (!path.StartsWith(rootWithSeparator, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) &&
        !string.Equals(path, root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
    {
        response.StatusCode = (int)HttpStatusCode.Forbidden;
        response.Close();
        return;
    }

    try
    {
        if (Directory.Exists(path))
        {
            string indexPath = Path.Combine(path, "index.html");
            if (File.Exists(indexPath))
            {
                path = indexPath;
            }
            else
            {
                await WriteDirectoryListingAsync(response, request.Url?.AbsolutePath ?? "/", path, request.HttpMethod == "HEAD");
                return;
            }
        }

        if (!File.Exists(path))
        {
            response.StatusCode = (int)HttpStatusCode.NotFound;
            response.Close();
            return;
        }

        response.ContentType = GetContentType(path, fallbackContentType);
        response.ContentLength64 = new FileInfo(path).Length;
        if (request.HttpMethod != "HEAD")
        {
            await using FileStream file = File.OpenRead(path);
            await file.CopyToAsync(response.OutputStream);
        }
        response.Close();
    }
    catch (UnauthorizedAccessException)
    {
        response.StatusCode = (int)HttpStatusCode.Forbidden;
        response.Close();
    }
    catch (IOException)
    {
        response.StatusCode = (int)HttpStatusCode.NotFound;
        response.Close();
    }
}

static void LogRequest(HttpListenerResponse response, string clientAddress, string requestLine)
{
    // Write log using Common Log Format
    // Reference: https://en.wikipedia.org/wiki/Common_Log_Format
    string timestamp = DateTimeOffset.Now.ToString("dd/MMM/yyyy:HH:mm:ss", CultureInfo.InvariantCulture);
    string size = response.ContentLength64 >= 0 ? response.ContentLength64.ToString(CultureInfo.InvariantCulture) : "-";
    Console.Error.WriteLine($"{clientAddress} - - [{timestamp}] \"{requestLine}\" {response.StatusCode} {size}");
}

static async Task WriteDirectoryListingAsync(HttpListenerResponse response, string requestPath, string directory, bool headOnly)
{
    StringBuilder html = new();
    string displayPath = WebUtility.HtmlEncode(requestPath);
    html.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Directory listing for ")
        .Append(displayPath).Append("</title></head><body><h1>Directory listing for ")
        .Append(displayPath).Append("</h1><hr><ul>");

    foreach (string entry in Directory.EnumerateFileSystemEntries(directory).OrderBy(entry => Path.GetFileName(entry), StringComparer.OrdinalIgnoreCase))
    {
        string name = Path.GetFileName(entry);
        bool isDirectory = Directory.Exists(entry);
        string linkName = Uri.EscapeDataString(name) + (isDirectory ? "/" : "");
        string label = WebUtility.HtmlEncode(name + (isDirectory ? "/" : ""));
        html.Append("<li><a href=\"").Append(linkName).Append("\">").Append(label).Append("</a></li>");
    }

    html.Append("</ul><hr></body></html>");
    byte[] body = Encoding.UTF8.GetBytes(html.ToString());
    response.ContentType = "text/html; charset=utf-8";
    response.ContentLength64 = body.Length;
    if (!headOnly)
    {
        await response.OutputStream.WriteAsync(body);
    }
    response.Close();
}

static string GetContentType(string path, string fallback)
{
    string? type = Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".html" or ".htm" => "text/html",
        ".css" => "text/css",
        ".csv" => "text/csv",
        ".gif" => "image/gif",
        ".ico" => "image/vnd.microsoft.icon",
        ".jpeg" or ".jpg" => "image/jpeg",
        ".js" => "text/javascript",
        ".json" => "application/json",
        ".png" => "image/png",
        ".svg" => "image/svg+xml",
        ".txt" => "text/plain",
        ".wasm" => "application/wasm",
        ".xml" => "application/xml",
        ".pdf" => "application/pdf",
        ".zip" => "application/zip",
        _ => null
    };
    return type ?? fallback;
}
