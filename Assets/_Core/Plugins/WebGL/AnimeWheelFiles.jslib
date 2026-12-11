mergeInto(LibraryManager.library, {
    $AnimeWheelFiles: { cancelPicker: null },

    AnimeWheelPickText__deps: ["$AnimeWheelFiles"],
    AnimeWheelPickText: function (receiverPtr, requestPtr, extensionsPtr) {
        var receiver = UTF8ToString(receiverPtr);
        var request = UTF8ToString(requestPtr);
        var extensions = UTF8ToString(extensionsPtr);
        if (AnimeWheelFiles.cancelPicker)
            AnimeWheelFiles.cancelPicker();

        var input = document.createElement("input");
        input.type = "file";
        input.accept = extensions;
        input.style.position = "fixed";
        input.style.left = "-10000px";
        var done = false;

        function finish(data) {
            if (done)
                return;
            done = true;
            AnimeWheelFiles.cancelPicker = null;
            if (input.parentNode)
                input.parentNode.removeChild(input);
            data.request = request;
            SendMessage(receiver, "OnTextFilePicked", JSON.stringify(data));
        }

        function cancel() {
            finish({ cancelled: true });
        }

        AnimeWheelFiles.cancelPicker = cancel;
        input.addEventListener("cancel", cancel);
        input.addEventListener("change", function () {
            var file = input.files[0];
            if (!file) {
                cancel();
                return;
            }
            var reader = new FileReader();
            reader.onload = function () {
                try {
                    var text = new TextDecoder("utf-8", { fatal: true }).decode(reader.result);
                    finish({ name: file.name, text: text });
                } catch (error) {
                    finish({ error: "Не удалось прочитать файл UTF-8." });
                }
            };
            reader.onerror = function () {
                finish({ error: "Не удалось открыть выбранный файл." });
            };
            reader.readAsArrayBuffer(file);
        });
        document.body.appendChild(input);
        input.click();
    },

    AnimeWheelDownloadText: function (namePtr, textPtr, includeBom) {
        var name = UTF8ToString(namePtr);
        var text = UTF8ToString(textPtr);
        var type = /\.json$/i.test(name) ? "application/json" : "text/csv;charset=utf-8";
        var url = URL.createObjectURL(new Blob([includeBom ? "\uFEFF" : "", text], { type: type }));
        var link = document.createElement("a");
        link.href = url;
        link.download = name;
        document.body.appendChild(link);
        link.click();
        document.body.removeChild(link);
        setTimeout(function () { URL.revokeObjectURL(url); }, 10000);
    }
});
