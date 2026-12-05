public class Builder : ContentBuilder
{
  public override IContentCollection GetContentCollection()
  {
    var content = new ContentCollection();

    // Import all the .png files from the images directory using the default importer and processor for .png files.
    content.Include<WildcardRule>("images/*.png");

    return content;
  }
