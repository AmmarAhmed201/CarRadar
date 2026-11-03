import { RoutesService, eLayoutType } from '@abp/ng.core';
import { inject, provideAppInitializer } from '@angular/core';

export const APP_ROUTE_PROVIDER = [
  provideAppInitializer(() => {
    configureRoutes();
  }),
];

function configureRoutes() {
  const routes = inject(RoutesService);
  routes.add([
    {
      path: '/listings',
      name: '::Menu:Listings',
      iconClass: 'fas fa-car',
      order: 1,
      layout: eLayoutType.application,
      requiredPolicy: 'CarRadar.Listings',
    },
    {
      path: '/listings/add',
      name: '::Menu:AddByLink',
      iconClass: 'fas fa-link',
      order: 2,
      layout: eLayoutType.application,
      requiredPolicy: 'CarRadar.Listings.CreateManual',
    },
    {
      path: '/sources',
      name: '::Menu:Sources',
      iconClass: 'fas fa-satellite-dish',
      order: 3,
      layout: eLayoutType.application,
      requiredPolicy: 'CarRadar.Sources.Manage',
    },
  ]);
}
