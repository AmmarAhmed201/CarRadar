import { RoutesService, eLayoutType } from '@abp/ng.core';
import { SettingTabsService } from '@abp/ng.setting-management/config';
import { inject, provideAppInitializer } from '@angular/core';
import { CarRadarSettingsComponent } from './settings/car-radar-settings.component';

export const APP_ROUTE_PROVIDER = [
  provideAppInitializer(() => {
    configureRoutes();
    configureSettingTabs();
  }),
];

function configureRoutes() {
  const routes = inject(RoutesService);
  routes.add([
    {
      path: '/',
      name: '::Menu:Dashboard',
      iconClass: 'fas fa-chart-line',
      order: 0,
      layout: eLayoutType.application,
      requiredPolicy: 'CarRadar.Dashboard',
    },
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

/** The CarRadar tab under Administration > Settings. */
function configureSettingTabs() {
  inject(SettingTabsService).add([
    {
      name: '::Settings:CarRadarTab',
      order: 1,
      requiredPolicy: 'CarRadar.Sources.Manage',
      component: CarRadarSettingsComponent,
    },
  ]);
}
