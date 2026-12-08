mergeInto(LibraryManager.library, {
  CampusOpenNamePrompt: function (defaultPtr) {
    var def = UTF8ToString(defaultPtr);
    if (typeof window.__campusPromptName === "function") {
      window.__campusPromptName(def);
      return 1;
    }
    return 0;
  }
});
