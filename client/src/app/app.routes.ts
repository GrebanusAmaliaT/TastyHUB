import { Routes } from '@angular/router';
import { authGuard, roleGuard } from './core/guards';

export const routes: Routes = [
  { path: '', title: 'TastyHUB — Ce pot găti?', loadComponent: () => import('./pages/home/home').then((m) => m.HomePage) },
  { path: 'cauta', title: 'Ce pot găti? — TastyHUB', loadComponent: () => import('./pages/search/search').then((m) => m.SearchPage) },
  { path: 'reteta/:idslug', loadComponent: () => import('./pages/recipe/recipe-detail').then((m) => m.RecipeDetailPage) },
  { path: 'reteta/:idslug/gatire', title: 'Mod de gătit — TastyHUB', loadComponent: () => import('./pages/cook/cook-mode').then((m) => m.CookModePage) },
  { path: 'publica', title: 'Publică o rețetă — TastyHUB', canActivate: [authGuard], loadComponent: () => import('./pages/publish/publish').then((m) => m.PublishPage) },
  { path: 'publica/:id', title: 'Editează rețeta — TastyHUB', canActivate: [authGuard], loadComponent: () => import('./pages/publish/publish').then((m) => m.PublishPage) },
  { path: 'camara', title: 'Cămara mea — TastyHUB', loadComponent: () => import('./pages/pantry/pantry').then((m) => m.PantryPage) },
  { path: 'profil', title: 'Profilul meu — TastyHUB', canActivate: [authGuard], loadComponent: () => import('./pages/profile/profile').then((m) => m.ProfilePage) },
  { path: 'provocari', title: 'Provocări — TastyHUB', loadComponent: () => import('./pages/challenges/challenges').then((m) => m.ChallengesPage) },
  { path: 'provocari/:id', title: 'Provocare — TastyHUB', loadComponent: () => import('./pages/challenges/challenge-detail').then((m) => m.ChallengeDetailPage) },
  { path: 'autentificare', title: 'Autentificare — TastyHUB', loadComponent: () => import('./pages/auth/auth').then((m) => m.AuthPage) },
  { path: 'resetare-parola', title: 'Resetare parolă — TastyHUB', loadComponent: () => import('./pages/auth/reset-password').then((m) => m.ResetPasswordPage) },
  { path: 'colectii', title: 'Colecțiile mele — TastyHUB', canActivate: [authGuard], loadComponent: () => import('./pages/collections/collections').then((m) => m.CollectionsPage) },
  { path: 'colectii/:id', title: 'Colecție — TastyHUB', loadComponent: () => import('./pages/collections/collection-detail').then((m) => m.CollectionDetailPage) },
  { path: 'notificari', title: 'Notificări — TastyHUB', canActivate: [authGuard], loadComponent: () => import('./pages/notifications/notifications').then((m) => m.NotificationsPage) },
  { path: 'panou-influencer', title: 'Panou Influencer — TastyHUB', canActivate: [roleGuard('Influencer', 'Admin')], loadComponent: () => import('./pages/influencer/influencer-panel').then((m) => m.InfluencerPanelPage) },
  { path: 'admin', title: 'Panou Administrator — TastyHUB', canActivate: [roleGuard('Admin')], loadComponent: () => import('./pages/admin/admin-panel').then((m) => m.AdminPanelPage) },
  { path: 'utilizator/:id', title: 'Profil — TastyHUB', loadComponent: () => import('./pages/user/user-profile').then((m) => m.UserProfilePage) },
  { path: 'bucatarii-comunitatii', title: 'Bucătarii comunității — TastyHUB', loadComponent: () => import('./pages/user/community-chefs').then((m) => m.CommunityChefsPage) },
  { path: '**', title: 'Pagină inexistentă — TastyHUB', loadComponent: () => import('./pages/not-found').then((m) => m.NotFoundPage) }
];
