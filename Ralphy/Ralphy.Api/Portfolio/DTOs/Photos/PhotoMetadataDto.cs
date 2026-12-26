namespace Ralphy.Api.Portfolio.DTOs.Photos
{
    /// <summary>
    /// EXIF the browser read off the original file before compression stripped
    /// it, plus the client's queue position. Every field is optional — a photo
    /// with no EXIF is the normal case, not an error.
    /// </summary>
    public class PhotoMetadataDto
    {
        public DateTime? TakenAt { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public int? SortOrder { get; set; }

        /// <summary>
        /// Camera and exposure. Unlike the coordinates, an implausible value
        /// here is dropped rather than rejected — it is decoration, and not
        /// worth failing an upload over.
        /// </summary>
        public CameraInfoDto? Camera { get; set; }
    }
}
