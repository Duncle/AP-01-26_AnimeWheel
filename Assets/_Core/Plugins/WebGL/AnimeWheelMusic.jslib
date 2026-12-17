mergeInto(LibraryManager.library, {
    AnimeWheelAudioCommand: function (action, id, value) {
        if (window.AnimeWheelMusic)
            window.AnimeWheelMusic.command(UTF8ToString(action), UTF8ToString(id), value);
    },
    AnimeWheelAudioChanges: function () {
        if (!window.AnimeWheelMusic)
            return 0;
        var state = window.AnimeWheelMusic.changes();
        return state ? stringToNewUTF8(state) : 0;
    },
    AnimeWheelAudioPosition: function () {
        return window.AnimeWheelMusic ? window.AnimeWheelMusic.position() : 0;
    }
});
