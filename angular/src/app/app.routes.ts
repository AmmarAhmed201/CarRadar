import { authGuard, permissionGuard } from '@abp/ng.core';
import { Routes } from '@angular/router';

export const APP_ROUTES: Routes = [
  {
    path: '',
    pathMatch: 'full',
    canActivate: [authGuard, permissionGuard],
    data: { requiredPolicy: 'CarRadar.Dashboard' },
    loadComponent: () => import('./dashboard/dashboard.component').then(c => c.DashboardComponent),
  },
  {
    path: 'listings',
    canActivate: [authGuard, permissionGuard],
    data: { requiredPolicy: 'CarRadar.Listings' },
    children: [
      {
        path: '',
        loadComponent: () => import('./listings/listings.component').then(c => c.ListingsComponent),
      },
      {
        path: 'add',
        canActivate: [permissionGuard],
        data: { requiredPolicy: 'CarRadar.Listings.CreateManual' },
        loadComponent: () => import('./listings/add-listing.component').then(c => c.AddListingComponent),
      },
      {
        path: ':id',
        loadComponent: () => import('./listings/listing-detail.component').then(c => c.ListingDetailComponent),
      },
    ],
  },
  {
    path: 'sources',
    canActivate: [authGuard, permissionGuard],
    data: { requiredPolicy: 'CarRadar.Sources.Manage' },
    loadComponent: () => import('./sources/sources.component').then(c => c.SourcesComponent),
  },
  {
    path: 'account',
    loadChildren: () => import('@abp/ng.account').then(c => c.createRoutes()),
  },
  {
    path: 'identity',
    loadChildren: () => import('@abp/ng.identity').then(c => c.createRoutes()),
  },
  {
    path: 'setting-management',
    loadChildren: () => import('@abp/ng.setting-management').then(c => c.createRoutes()),
  },
];
