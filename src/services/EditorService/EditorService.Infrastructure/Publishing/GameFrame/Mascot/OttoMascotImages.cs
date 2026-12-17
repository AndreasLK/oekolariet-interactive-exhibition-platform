namespace EditorService.Infrastructure.Publishing.GameFrame.Mascot
{
        /// <summary>
        /// Provides the local static asset routes for the Otto Odder mascot animations.
        /// Both <c>ScreenServer.Kiosk</c> and <c>EditorService.Presentation</c> host these GIFs under
        /// <c>wwwroot/mascot/</c>, keeping kiosks offline-capable without embedding base64 blobs in published JSON.
        /// </summary>
        public static class OttoMascotImages
        {
                private const string MASCOT_ROUTE_PREFIX = "/mascot/";

                /// <summary>Otto waves hello on the start screen.</summary>
                public const string WAVING = MASCOT_ROUTE_PREFIX + "otto_waving.gif";

                /// <summary>Gets the static route for Otto waving hello on the start screen.</summary>
                public static string Waving => WAVING;
        }
}
