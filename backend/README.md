# KuittiFlow API

This ASP.NET Core API reads a receipt image with a local Tesseract process and returns editable data for the browser. The parser targets Finnish euro receipts with one item per line. It also recognizes English total labels.

## Start locally

Use the .NET 10 LTS SDK and Tesseract with the Finnish and English language packs. On Debian or Ubuntu the OCR packages are `tesseract-ocr`, `tesseract-ocr-fin` and `tesseract-ocr-eng`. Check that `tesseract --list-langs` includes both `fin` and `eng`.

By default the API looks for `tesseract` on your PATH. If needed, set the executable path in the same terminal before starting the API. For example, on Windows use PowerShell.

```powershell
$env:Ocr__Executable = "C:\Program Files\Tesseract-OCR\tesseract.exe"
& $env:Ocr__Executable --list-langs
```

Set `Ocr__Languages` to change the default `fin+eng` language selection. For example, use `eng` to try an English receipt with only English language data installed.

Run the following command at the repository root.

```sh
dotnet run --project backend/KuittiFlow.Api
```

The API listens on `http://localhost:5254`. Keep this unauthenticated demo on loopback. Browser requests are limited to HTTP origins on `localhost` and `127.0.0.1` at ports 3000, 5173 and 5254. Only use images you trust.

## Try a receipt

Run these commands in a second terminal. Substitute the path to your own test image. On Windows PowerShell, use `curl.exe`.

```sh
curl http://localhost:5254/api/health
curl -F "image=@receipt.png" http://localhost:5254/api/receipts
```

`GET /api/health` checks that the web process is running. It does not start Tesseract.

`POST /api/receipts` accepts a single multipart file named `image`. Send a PNG or JPEG with a matching media type, at most 8 MiB and 32 million pixels. The API checks the image header and pipes the buffered upload into Tesseract. It has no database, does not send the image to a cloud service and does not keep a receipt archive. Each request gets a new ID.

### Example response

```json
{
  "receiptId": "f4571b9c-8521-47a8-84a2-1125926fb1bc",
  "storeName": "TESTIKAUPPA",
  "receiptDate": "2026-02-07",
  "totalAmount": 3.39,
  "currency": "EUR",
  "confidence": "medium",
  "items": [
    { "name": "MAITO", "amount": 1.29 },
    { "name": "SUKLAA", "amount": 2.10 }
  ],
  "signals": {
    "itemsMissing": false,
    "totalMismatch": false,
    "totalMissing": false,
    "dateMissing": false,
    "storeMissing": false,
    "needsReview": false
  }
}
```

The parser uses the first non-empty line as a possible store name, looks for a day-first date with a four-digit year and accepts a comma or dot before the cents. It reads item prices at the ends of lines before the total. Labels such as `YHTEENSÄ`, `MAKSETTAVA`, `SUMMA` and `TOTAL` identify a printed total. If two printed totals disagree, the API leaves the amount empty.

The fields `storeName`, `receiptDate` and `totalAmount` can be `null`. Missing fields, missing items or a difference of more than two cents between items and total set `needsReview` to `true`. Confidence is a simple completeness indicator (`low` or `medium`). Always check the result against the image. Complex layouts, folded paper, poor lighting and prices without a decimal separator can lead to missing or incorrect rows. Currency is assumed to be EUR.

### Troubleshooting

| HTTP status | What to check |
| --- | --- |
| 400 | Send a valid multipart form with exactly one non-empty image file. |
| 403 | Open the browser app from one of the allowed local origins. |
| 413 | Reduce the image size. |
| 415 | Check the form type, media type, file header and dimensions. |
| 422 | Use a readable image with clear text. |
| 429 | Wait for one of the two active OCR requests to finish. |
| 503 | Verify the executable path and installed Tesseract language packs. |
| 504 | OCR exceeded 30 seconds. Crop the image and try again. |

## Build and test

The console checks cover receipt parsing, validation, multipart uploads and OCR failure responses. They use the SDK and ASP.NET Core shared framework and run without an installed OCR engine. A failed check exits with a nonzero status.

```sh
dotnet build kuittiflow.sln -c Release
dotnet run --project backend/KuittiFlow.Tests -c Release --no-build
```

To include the installed OCR engine, make a clean PNG of these five lines in a large, dark, monospaced font on white. Save the image outside the repository.

```text
TESTIKAUPPA
07.02.2026
MAITO 1,29
SUKLAA 2,10
TOTAL 3,39 EUR
```

```sh
dotnet run --project backend/KuittiFlow.Tests -c Release --no-build -- --ocr-sample /path/to/sample.png
```

The extra check expects two item rows and a total of 3.39 EUR.
