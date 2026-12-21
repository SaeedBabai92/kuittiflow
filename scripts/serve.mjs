import { createServer } from "node:http";
import { readFile } from "node:fs/promises";

const assets = new Map([
    ["/", ["index.html", "text/html"]],
    ["/index.html", ["index.html", "text/html"]],
    ["/app.js", ["app.js", "text/javascript"]],
    ["/styles.css", ["styles.css", "text/css"]]
]);

createServer(async (req, res) => {
    const asset = assets.get(req.url.split("?")[0]);
    if (req.method !== "GET" || !asset) {
        res.writeHead(404).end();
        return;
    }
    const [file, type] = asset;
    try {
        const data = await readFile(new URL("../" + file, import.meta.url));
        res.writeHead(200, {
            "Content-Type": type + "; charset=utf-8",
            "Cache-Control": "no-store",
            "X-Content-Type-Options": "nosniff"
        }).end(data);
    } catch {
        res.writeHead(500).end("Cannot read application asset.");
    }
}).listen(5173, "127.0.0.1", () => {
    console.log("KuittiFlow is running at http://127.0.0.1:5173/");
});
