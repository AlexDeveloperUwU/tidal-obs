using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Storage.Streams;

namespace TidalWidget.Utils
{
    public static class ThumbnailConverter
    {
        /// <summary>
        /// Asynchronously converts an IRandomAccessStreamReference (from the media controls)
        /// into a byte array that can be easily used or serialized.
        /// </summary>
        /// <param name="thumbnailReference">The thumbnail reference from MediaProperties.</param>
        /// <returns>A byte array of the image, or null if conversion fails or the reference is null.</returns>
        public static async Task<byte[]?> GetBytesFromReferenceAsync(
            IRandomAccessStreamReference? thumbnailReference
        )
        {
            if (thumbnailReference == null)
            {
                return null;
            }

            try
            {
                // Open the stream asynchronously.
                // The 'using' ensures it's disposed correctly.
                using (
                    IRandomAccessStreamWithContentType stream =
                        await thumbnailReference.OpenReadAsync()
                )
                {
                    if (stream.Size == 0)
                    {
                        return null;
                    }

                    // Create a buffer of the exact size of the stream.
                    var buffer = new byte[stream.Size];

                    // Read the entire stream into the buffer.
                    await stream.ReadAsync(
                        buffer.AsBuffer(),
                        (uint)buffer.Length,
                        InputStreamOptions.None
                    );

                    return buffer;
                }
            }
            catch (Exception)
            {
                // The thumbnail might be unavailable or the stream might be closed.
                // It's safe to return null in this case.
                return null;
            }
        }
    }
}
