# KuittiFlow

A small Finnish receipt tracker for comparing this week's or month's spending with the previous period. It runs without an account and keeps the spending history in the browser.

**[Try the browser demo](https://saeedbabai92.github.io/kuittiflow/)** · [C# API and example response](backend/README.md) · [Test workflow](https://github.com/SaeedBabai92/kuittiflow/actions/workflows/ci.yml)

## Try it in a minute

1. Choose **Kokeile esimerkkikuitteja** to load five sample purchases.
2. Open **Vertailu** and switch between weeks and months.
3. Choose **Lisää kuitti** on the home screen and enter a store, date and amount. Try `12,50`.
4. Remove the examples in **Asetukset**. Your own entries stay in the list.

The demo stores entries in this browser's local storage. Clearing site data removes them. Use sample purchases on a shared device. The public demo supports manual entry. To read images, run the app locally.

## How it works

| Part | Responsibility |
| --- | --- |
| [Browser app](app.js) | Plain JavaScript, HTML and CSS. Stores confirmed purchases, sums integer cents and compares calendar periods. |
| [Local API](backend/KuittiFlow.Api) | ASP.NET Core on .NET 10. Accepts a JPEG or PNG and runs Tesseract locally to extract store, date, items and total. |
| [Receipt checks](backend/KuittiFlow.Tests) | Exercises parsing, inconsistent totals, upload limits and error handling. |

The home screen shows the ten latest purchases first. Summaries use **all** receipts in the period, including older entries hidden by the list limit. Weeks start on Monday. Dates follow the purchase date recorded on each receipt.

## Run locally

From the repository root, use Node.js 22 or later. No npm install is required.

```sh
node scripts/serve.mjs
```

Open [the local app](http://127.0.0.1:5173/). For image recognition, install the .NET 10 SDK and Tesseract with Finnish and English language data. In a second terminal run the following command.

```sh
dotnet run --project backend/KuittiFlow.Api
```

Choose **Lue tiedot kuvasta**. The browser sends the selected image to the local API. Verify the proposed fields before saving. Only the confirmed purchase details are kept. See the [API guide](backend/README.md) for limits and troubleshooting.

## Verify

```sh
node --test tests/frontend.test.cjs
dotnet build kuittiflow.sln -c Release
dotnet run --project backend/KuittiFlow.Tests -c Release --no-build
```

These checks use synthetic data and can run without an OCR installation. The [optional OCR check](backend/README.md#build-and-test) also exercises Tesseract.

[Contributing](CONTRIBUTING.md) · [Next steps](docs/roadmap.md) · [MIT license](LICENSE)
