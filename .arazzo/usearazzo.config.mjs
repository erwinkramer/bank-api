// usearazzo configuration for the Bank API workflows in this folder.
// Loaded via --config; see https://usearazzo.com/docs/cli/#config
/** @type {import('@usearazzo/cli').Config} */
export default {
  runner: {
    execute: {
      executeOptions: {
        bankApiV1: {
          requestInterceptor: (request) => {
            request.headers['Ocp-Apim-Subscription-Key'] =
              process.env.BANK_APIKEY_HEADER;
          },
        },
      },
    },
  },
};
