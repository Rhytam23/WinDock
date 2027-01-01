using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace WinDock
{
    // Read only the active local transport session. No artwork or history is written to disk.
    internal sealed class Media : IDisposable
    {
        GlobalSystemMediaTransportControlsSessionManager manager;
        public string Title { get; private set; }
        public Bitmap Artwork { get; private set; }
        bool pending, disposed;
        DateTime next;

        // Framework csc reads split system metadata. Its SDK-only AsTask overloads
        // expect the combined Windows.winmd, so await completion without blocking.
        static async Task<T> Read<T>(IAsyncOperation<T> operation)
        {
            var info = (IAsyncInfo)operation;
            try
            {
                for (int i = 0; info.Status == AsyncStatus.Started; i++)
                {
                    if (i >= 150) { info.Cancel(); throw new TimeoutException(); }
                    await Task.Delay(32);
                }
                return operation.GetResults();
            }
            finally { info.Close(); }
        }

        public async void Refresh(Action changed)
        {
            if (disposed || pending || DateTime.UtcNow < next) return;
            pending = true;
            next = DateTime.UtcNow.AddSeconds(4);
            try
            {
                if (manager == null) manager = await Read(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                var session = manager.GetCurrentSession();
                var info = session == null ? null : await Read(session.TryGetMediaPropertiesAsync());
                string title = info == null || string.IsNullOrEmpty(info.Title) ? null :
                    string.IsNullOrEmpty(info.Artist) ? info.Title : info.Title + " – " + info.Artist;
                if (disposed || Title == title) return;
                Title = title;
                if (Artwork != null) { Artwork.Dispose(); Artwork = null; }
                changed();
                if (info == null || info.Thumbnail == null) return;
                using (var stream = await Read(info.Thumbnail.OpenReadAsync()))
                {
                    if (disposed || stream.Size > 4194304) return;
                    byte[] data = new byte[stream.Size];
                    using (var reader = new DataReader(stream.GetInputStreamAt(0)))
                    {
                        var load = reader.LoadAsync((uint)data.Length);
                        if (await Read<uint>(load) != data.Length || disposed) return;
                        reader.ReadBytes(data);
                    }
                    using (var source = new MemoryStream(data))
                    using (var image = Image.FromStream(source)) Artwork = new Bitmap(image, 36, 36);
                }
            }
            catch (Exception ex)
            {
                next = DateTime.UtcNow.AddMinutes(1);
                Log.Write("media status: " + ex.GetType().Name);
            }
            finally { pending = false; }
        }

        public void Dispose()
        {
            disposed = true;
            if (Artwork != null) Artwork.Dispose();
        }
    }
}
