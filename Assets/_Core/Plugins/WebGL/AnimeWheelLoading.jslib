mergeInto(LibraryManager.library, {
    AnimeWheelSetLoadingTheme: function (colorsPtr) {
        try {
            // The Web template runs before Unity can read PlayerPrefs.
            localStorage.setItem("AnimeWheel.loading.v1:" + location.pathname, UTF8ToString(colorsPtr));
        } catch (error) {
            // Storage can be disabled. The next launch uses the built-in palette.
        }
    },

    AnimeWheelMenuReady: function () {
        window.dispatchEvent(new Event("anime-wheel-menu-ready"));
    }
});
