// The thinking view's marks (W3, the owner 2026-10-19: "a mark key"): the moments he marked with M, as a file the page
// downloads for him to hand over (marks.txt, Sim/Marks.cs's text). Nothing here knows the game.
mergeInto(LibraryManager.library, {

  LovMarks_Save: function (name, text) {
    if (typeof document === 'undefined') return;
    var blob = new Blob([UTF8ToString(text)], { type: 'text/plain' });
    var a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = UTF8ToString(name);
    document.body.appendChild(a);
    a.click();
    setTimeout(function () { URL.revokeObjectURL(a.href); a.remove(); }, 0);
  }
});
