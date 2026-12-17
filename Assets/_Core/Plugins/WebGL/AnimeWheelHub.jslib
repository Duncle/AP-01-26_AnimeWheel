mergeInto(LibraryManager.library, {
  AnimeWheelPlaceHub: function (x, y, diameter, bottom, count, palette) {
    if (window.AnimeWheelHub)
      window.AnimeWheelHub.place(x, y, diameter, bottom, count, UTF8ToString(palette));
  },
  AnimeWheelHideHub: function () {
    if (window.AnimeWheelHub) window.AnimeWheelHub.hide();
  }
});
