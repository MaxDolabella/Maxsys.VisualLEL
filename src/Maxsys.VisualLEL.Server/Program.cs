using System;
using System.IO;
using System.Text;
using Maxsys.VisualLEL.Server;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Laço principal: lê um pedido por linha da entrada padrão e escreve uma resposta por linha
// na saída padrão. Termina quando a entrada fecha (a extensão do VS Code encerrou).
//
// Pedido:   { "id": 7, "method": "open", "params": { ... } }
// Resposta: { "id": 7, "result": { ... } }   ou   { "id": 7, "error": { "message": "..." } }

// UTF-8 sem BOM (a marca invisível de início de arquivo): o outro lado lê JSON puro.
var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

using var input = new StreamReader(Console.OpenStandardInput(), encoding);
using var output = new StreamWriter(Console.OpenStandardOutput(), encoding) { AutoFlush = true, NewLine = "\n" };

string? line;
while ((line = input.ReadLine()) != null)
{
    if (line.Trim().Length == 0)
    {
        continue;
    }

    JObject response = Answer(line);
    output.WriteLine(response.ToString(Formatting.None));
}

static JObject Answer(string line)
{
    JToken? id = null;

    try
    {
        JObject request = JObject.Parse(line);
        id = request["id"];

        string method = (string?)request["method"] ?? "";
        JObject parameters = request["params"] as JObject ?? new JObject();

        return new JObject
        {
            ["id"] = id,
            ["result"] = RequestHandler.Handle(method, parameters),
        };
    }
    catch (Exception exception)
    {
        // Um pedido ruim não derruba o programa: o erro volta como resposta e o laço continua.
        return new JObject
        {
            ["id"] = id,
            ["error"] = new JObject { ["message"] = exception.Message },
        };
    }
}
