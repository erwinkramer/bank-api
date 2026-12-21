# Arazzo

This folder contains a basic [Arazzo](https://spec.openapis.org/arazzo/latest.html) workflow for some operations in the Bank API.

## Visualize

Navigate to the [Arazzo UI for the Bank API](https://arazzo-ui.jentic.com/?document=https%3A%2F%2Fraw.githubusercontent.com%2Ferwinkramer%2Fbank-api%2Frefs%2Fheads%2Fmain%2F.arazzo%2Fv1.arazzo.yaml) to visualize the workflow.

## Execute

Runs against the live API with the [usearazzo](https://usearazzo.com) CLI. API authentication is configured in [usearazzo.config.mjs](usearazzo.config.mjs), which sets the `Ocp-Apim-Subscription-Key` header from the `BANK_APIKEY_HEADER` environment variable:

```powershell
npm install -g @usearazzo/cli

$env:BANK_APIKEY_HEADER = "Lifetime Subscription"

usearazzo run-workflow .arazzo/v1.arazzo.yaml `
  --config .arazzo/usearazzo.config.mjs `
  --workflow-id getAndUpdateBank `
  --inputs '{"page":1,"pageSize":21}'
```

When running against the corporate proxy, make sure Node trusts the local root CAs first (see the root [README](../README.md#troubleshooting)).
