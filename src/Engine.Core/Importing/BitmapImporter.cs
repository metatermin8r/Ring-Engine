using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using StbImageSharp;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    private void WriteBitmap(byte[] image, string path, string sourceName)
    {
        // Check the size before unpacking, so a tiny file cannot ask for a huge image.
        using (var header = new MemoryStream(image))
        {
            if (ImageInfo.FromStream(header) is not ImageInfo info)
            {
                throw new ImportException($"{sourceName} is not an image this can read. Use PNG or TGA.");
            }

            if (info.Width > BitmapTag.MaxSize || info.Height > BitmapTag.MaxSize)
            {
                throw new ImportException(
                    $"{sourceName} is {info.Width} by {info.Height} pixels. The most allowed is {BitmapTag.MaxSize} each way.");
            }
        }

        ImageResult pixels;
        try
        {
            pixels = ImageResult.FromMemory(image, ColorComponents.RedGreenBlueAlpha);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IndexOutOfRangeException or EndOfStreamException)
        {
            throw new ImportException($"{sourceName} is damaged. {exception.Message}");
        }

        TagDocument document = OpenOrCreate(path);
        TagDefinition definition = document.Slot.Definition;
        Tag tag = _fresh ? definition.CreateTag() : document.Slot.Tag;
        Save(document, (Tag)Set(definition.Struct, tag,
            ("source", sourceName),
            ("width", pixels.Width),
            ("height", pixels.Height),
            ("pixels", new TagData(pixels.Data))));
    }
}
