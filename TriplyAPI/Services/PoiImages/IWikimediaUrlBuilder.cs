namespace TriplyApi.Services.PoiImages;

public interface IWikimediaUrlBuilder
{
    PoiImageResultItem BuildFromFileName(string fileName);
}
