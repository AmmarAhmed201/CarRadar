import { Environment } from '@abp/ng.core';

const baseUrl = 'http://localhost:4200';

const oAuthConfig = {
  issuer: 'https://localhost:44301/',
  redirectUri: baseUrl,
  clientId: 'CarRadar_App',
  responseType: 'code',
  scope: 'offline_access CarRadar',
  requireHttps: true,
};

export const environment = {
  production: false,
  application: {
    baseUrl,
    name: 'CarRadar',
  },
  oAuthConfig,
  apis: {
    default: {
      url: 'https://localhost:44301',
      rootNamespace: 'CarRadar',
    },
    AbpAccountPublic: {
      url: oAuthConfig.issuer,
      rootNamespace: 'AbpAccountPublic',
    },
  },
} as Environment;
