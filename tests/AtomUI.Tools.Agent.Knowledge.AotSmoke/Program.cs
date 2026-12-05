using System.Text;
using AtomUI.Tools.Agent.Knowledge;

const string manifest = """
    {
      "schemaVersion": 1,
      "standard": 1,
      "assembly": {
        "name": "Fixture",
        "version": "1.0.0"
      },
      "extractor": {
        "name": "Fixture.Extractor",
        "version": "1.0.0"
      },
      "dependencies": [],
      "xmlns": [],
      "components": [],
      "dataTypes": [],
      "enums": [],
      "globalTokens": [],
      "standaloneControlTokens": [
        {
          "id": "T:Fixture.DetachedToken",
          "tokens": [
            {
              "name": "Margin",
              "type": "int"
            }
          ]
        }
      ]
    }
    """ + "\n";

const string bundle = """
    {"schemaVersion":1,"provenance":{"standard":1,"conformanceLevel":"L1","product":"Fixture","version":"1.0.0","repository":"Fixture/Fixture","extractor":{"name":"Fixture.Extractor","version":"1.0.0"},"tool":{"name":"fixture-docs","version":"1.0.0"}},"product":{"id":"Fixture","displayName":"Fixture","description":{"en":"Fixture product"},"defaultLanguage":"en","languages":["en"],"visibility":"public"},"assemblies":[{"name":"Fixture"}],"components":[{"id":"T:Fixture.Button","assembly":"Fixture","name":"Button","kind":"control","category":"general","namespace":"Fixture","summary":{"en":"A button"}}],"standaloneControlTokens":[{"id":"T:Fixture.DetachedToken","assembly":"Fixture","tokens":[{"name":"Margin","type":"int","summary":{"en":"The margin."},"values":{"light":"4"}}]}],"tokenVariants":[{"id":"light","dimensions":{"appearance":"Light"},"featured":true}],"externalTypes":[{"id":"T:Fixture.External","product":"Provider","productVersion":"1.2.0","url":"https://docs.example.org/provider/external.md"}]}
    """ + "\n";

const string tokenValues = """
    {
      "contractVersion": 1,
      "variants": [
        {
          "id": "light",
          "dimensions": {
            "appearance": "Light"
          },
          "featured": true
        }
      ],
      "globalTokens": {},
      "controlTokens": {
        "T:Fixture.ButtonToken": {
          "Padding": {
            "light": "4"
          }
        }
      }
    }
    """ + "\n";

try
{
    Check("knowledge manifest", manifest, KnowledgeJsonWriter.Write(KnowledgeJsonReader.Read(manifest)));

    var document = BundleJsonReader.Read(bundle);
    Check("product bundle with standalone Control Tokens", bundle, BundleJsonWriter.Write(document));
    var bundleDiagnostics = BundleValidator.Validate(document);
    if (bundleDiagnostics.Count != 0)
    {
        throw new InvalidDataException(string.Join("\n", bundleDiagnostics));
    }

    var snapshot = TokenValuesJson.Read(tokenValues);
    Check("Token snapshot", tokenValues, TokenValuesJson.Write(snapshot));
    var tokenDiagnostics = TokenValuesValidator.Validate(snapshot);
    if (tokenDiagnostics.Count != 0)
    {
        throw new InvalidDataException(string.Join("\n", tokenDiagnostics));
    }

    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

static void Check(string name, string expected, string actual)
{
    if (!Encoding.UTF8.GetBytes(expected).AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(actual)))
    {
        throw new InvalidDataException($"The {name} changed during the round trip.");
    }

    Console.WriteLine($"Verified {name}.");
}
