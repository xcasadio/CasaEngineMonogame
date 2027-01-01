using CasaEngine.EditorServices.Tiled;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>Layers stored in Tiled groups are imported flat, under "Group/Layer".</summary>
public sealed class TiledMapGroupImportTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("casa-tiled-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private const string Tmx = """
        <map orientation="orthogonal" width="2" height="1" tilewidth="16" tileheight="16">
          <tileset firstgid="1" name="t" tilewidth="16" tileheight="16" columns="1" tilecount="1"><image source="t.png" width="16" height="16"/></tileset>
          <layer name="Ground" width="2" height="1"><data encoding="csv">1,0</data></layer>
          <group name="Decor" offsetx="4">
            <properties><property name="zone" value="north"/><property name="kind" value="group"/></properties>
            <layer name="Back" width="2" height="1"><properties><property name="kind" value="layer"/></properties><data><tile gid="1"/><tile/></data></layer>
            <group name="Inner" visible="0">
              <layer name="Front" width="2" height="1"><data encoding="csv">0,1</data></layer>
              <objectgroup name="Spawns"><object id="7" x="1" y="2"/></objectgroup>
            </group>
            <layer name="Back" width="2" height="1"><data encoding="csv">1,1</data></layer>
          </group>
          <imagelayer name="Sky"><image source="sky.png"/></imagelayer>
        </map>
        """;

    private const string Tmj = """
        { "orientation": "orthogonal", "width": 2, "height": 1, "tilewidth": 16, "tileheight": 16,
          "tilesets": [ { "firstgid": 1, "name": "t", "tilewidth": 16, "tileheight": 16, "columns": 1, "tilecount": 1, "image": "t.png", "imagewidth": 16, "imageheight": 16 } ],
          "layers": [
            { "type": "tilelayer", "name": "Ground", "data": [1, 0] },
            { "type": "group", "name": "Decor", "offsetx": 4,
              "properties": [ { "name": "zone", "value": "north" }, { "name": "kind", "value": "group" } ],
              "layers": [
                { "type": "tilelayer", "name": "Back", "data": [1, 0], "properties": [ { "name": "kind", "value": "layer" } ] },
                { "type": "group", "name": "Inner", "visible": false, "layers": [
                  { "type": "tilelayer", "name": "Front", "data": [0, 1] },
                  { "type": "objectgroup", "name": "Spawns", "objects": [ { "id": 7, "x": 1, "y": 2 } ] } ] },
                { "type": "tilelayer", "name": "Back", "data": [1, 1] } ] },
            { "type": "imagelayer", "name": "Sky", "image": "sky.png" } ] }
        """;

    [Fact]
    public void ATintedOrParallaxLayer_IsReportedAsNotCarried()
    {
        string path = Path.Combine(_directory, "tint.tmj");
        File.WriteAllText(path, Tmj.Replace("\"name\": \"Ground\",", "\"name\": \"Ground\", \"tintcolor\": \"#ff0000\",")
            .Replace("\"type\": \"imagelayer\",", "\"type\": \"imagelayer\", \"parallaxx\": 0.5,"));

        TiledMapImportDocument map = new TiledMapImporter().Import(path);

        string lost = Assert.Single(map.Warnings, warning => warning.Contains("parallax"));
        Assert.Contains("'Ground'", lost);
        Assert.Contains("'Sky'", lost);
    }

    [Theory]
    [InlineData("map.tmx", Tmx)]
    [InlineData("map.tmj", Tmj)]
    public void GroupedLayers_AreImportedFlat_InTiledOrder(string fileName, string text)
    {
        string path = Path.Combine(_directory, fileName);
        File.WriteAllText(path, text);

        TiledMapImportDocument map = new TiledMapImporter().Import(path);

        Assert.Equal(new[] { "Ground", "Decor/Back", "Decor/Inner/Front", "Decor/Back" }, map.Layers.Select(layer => layer.Name));
        Assert.Equal(new[] { 0f, 0.1f, 0.2f, 0.1f * 3 }, map.Layers.Select(layer => layer.ZOffset));
        Assert.Equal(new[] { 0, -1 }, map.Layers[1].Tiles);
        Assert.Equal("north", map.Layers[2].CustomProperties["zone"]);
        Assert.Equal("layer", map.Layers[1].CustomProperties["kind"]);
        Assert.Empty(map.Layers[0].CustomProperties);

        TiledObjectLayer objects = Assert.Single(map.ObjectLayers);
        Assert.Equal("Decor/Inner/Spawns", objects.Name);
        Assert.Equal("north", objects.CustomProperties["zone"]);
        Assert.Equal(7, Assert.Single(objects.Objects).Id);

        Assert.Contains("Decor/Inner/Spawns", Assert.Single(map.Warnings, warning => warning.Contains("Object layers")));
        string lost = Assert.Single(map.Warnings, warning => warning.Contains("offset"));
        Assert.Contains("'Decor'", lost);
        Assert.Contains("'Decor/Inner'", lost);
        Assert.Contains("Sky", Assert.Single(map.Warnings, warning => warning.Contains("Image layers")));
    }
}
