# employee-management-ui

Angular 19 + Angular Material 19 front end of the Employee Management & Attendance System.
Setup, architecture and the full guide live in the repository root `README.md` and `documentation/`.

Always use the project-local Angular CLI (`npx ng …` or the npm scripts), never a global `ng`.

| Script | What it does |
|---|---|
| `npm start` | Dev server on <http://localhost:4200>; `/api` is proxied to `https://localhost:7080` (`proxy.conf.json`) |
| `npm run lint` | ESLint (angular-eslint) for TypeScript and templates |
| `npm run format` / `npm run format:check` | Prettier write / check |
| `npm run test:ci` | Unit tests once in headless Chrome |
| `npm run build` | Production build into `dist/` |
