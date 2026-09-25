window.downloadFile = (filename, content) => {
    const blob = new Blob([content], { type: "text/csv;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const element = document.createElement("a");

    element.href = url;
    element.download = filename;
    document.body.appendChild(element);
    element.click();
    element.remove();
    URL.revokeObjectURL(url);
};