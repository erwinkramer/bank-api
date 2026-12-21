# Arazzo

This folder contains a basic [Arazzo](https://spec.openapis.org/arazzo/latest.html) workflow for some operations in the Bank API.

## Visualize

Use [Arazzo for VS Code — by ConnEthics](https://marketplace.visualstudio.com/items?itemName=connethics.arazzo-vscode) to visualize the workflow.

## Execute

Runs against the live API with the [UseArazzo CLI](https://usearazzo.com/cli/). API authentication is configured in [usearazzo.config.mjs](usearazzo.config.mjs), which sets the `Ocp-Apim-Subscription-Key` header from the `BANK_APIKEY_HEADER` environment variable:

```pwsh
npm install -g @usearazzo/cli

setx BANK_APIKEY_HEADER "Lifetime Subscription"

usearazzo run-workflow .arazzo/v1.arazzo.yaml `
  --config .arazzo/usearazzo.config.mjs `
  --workflow-id getAndUpdateBank `
  --inputs '{"page":1,"pageSize":21}'
```

When running against the corporate proxy, make sure Node trusts the local root CAs first (see the root [README](../README.md#troubleshooting)).
