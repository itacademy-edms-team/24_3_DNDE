# Пользовательский mobile-first клиент системы RecallApp

[Ссылка](./README.TEMPLATE.md) на исходный README.md шаблона, по которому создавался проект.

Стек: React, TypeScript, Vite, React Router, TanStack Query, Mantine, Tailwind, Axios. 

Тесты: Vitest в реальном браузере через Playwright.

## Структура проекта

Каталоги `src/` разложены по слоям: `app` → `pages` → `features` → `shared`. 
Правило одно: импортировать только с нижнего слоя (линтером не проверяется). 
Внутри фичи `ui/` зовёт `api/`, а `api/` про `ui/` не знает.

```text
public/                         # статика, попадает в сборку как есть (favicon.svg, icons.svg)
src/
    app/                        # каркас приложения: роутер, провайдеры, рамка страниц, глобальные ошибки
        routes.tsx              # дерево маршрутов без привязки к истории
        router.tsx              # браузерный роутер
        providers.tsx           # корневые провайдеры: Mantine, тосты, кэш TanStack Query
        AppLayout.tsx           # разметка приложения: шапка, навигационне меню, основное содержимое
        MainNav.tsx             # навигационне меню
        FatalErrorGuard.tsx     # перехватчик React ошибок и слушатель не React ошибок
        FatalErrorModal.tsx     # модалка фатальной ошибки
        globalErrors.ts         # единая реакция на ошибки запросов и мутаций
        NotFoundPage.tsx        # страница 404
    pages/                      # маршруты: тонкие страницы, собирают компоненты в features/
        account/                # профиль
        home/                   # главная
        sets/                   # наборы: список, редактор, предпросмотр
    features/                   # фичи по предметным областям; у каждой api/, model/, ui/
        account/                # профиль пользователя
        media/                  # изображения: загрузка и подписанные ссылки
        session/                # сессия и вход/выход через BFF
        sets/                   # наборы и элементы
            api/                # запросы к API и хуки TanStack Query
            model/              # типы контрактов и чистая логика
            ui/                 # компоненты, относящиеся к данной фиче
    shared/                     # общее без привязки к фичам
        api/
            apiConfig.ts        # адреса API и BFF из переменных окружения
            clients/            # API-клиенты: apiClient (доменный API), authClient (служебные эндпоинты BFF)
            errors/             # ProblemDetails → ErrorView, тексты кодов, тосты ошибок
        ui/                     # AppHeader, ErrorState, notifyInfo
    styles/
        app.css                 # слои стилей Tailwind и Mantine
    test/
        setup.ts                # общая точка инициализации тестов: подключает стили приложения
    main.tsx                    # входная точка приложения
    vite-env.d.ts               # типы переменных окружения VITE_*
index.html                      # HTML-шаблон Vite
Dockerfile.development          # dev-образ с Vite dev-сервером
.dockerignore
package.json
package-lock.json               
eslint.config.js                # ESLint конфигурация: typescript-eslint, react-hooks, react-refresh
postcss.config.js               # PostCSS конфигурация: пресет Mantine, брейкпоинты
tsconfig.json                   # Typescript root-конфигурация: ссылки на tsconfig.app.json и tsconfig.node.json
tsconfig.app.json               # Typescript конфигурация для src (алиас @/ → src/)
tsconfig.node.json              # Typescript конфигурация для vite.config.ts
vite.config.ts                  # Vite конфигурация: плагины, алиасы, настройки dev-сервера и настройки Vitest
```

Тесты лежат рядом с кодом (`*.test.ts`, `*.test.tsx`).

## Запуск

Основной споособ через Docker: сервис `client-web` поднимает Vite dev-сервер, он доступен через edge-proxy.

```sh
docker compose up -d --build client-web
```

Приложение - `https://app.recallapp.localhost`. Изменения исходников подхватываются сами (HMR).

Исходники примонтированы с хоста, а `node_modules` лежат в анонимном томе, который создаётся из образа. 
Поэтому после изменения зависимостей (изменения `package.json`) образ пересобирается, а том пересоздаётся:

```sh
docker compose up -d --build --renew-anon-volumes client-web
```

Без Docker: 

```sh
npm ci
npm run dev
```
Приложение будет доступно по адресу в браузере: `http://localhost:5173`. 
Запросы API и сессии уходят на BFF (адреса в `shared/api/apiConfig.ts`), так что BFF должен быть поднят и этот origin должен быть у него в списке разрешённых.

- `npm run build` - production-сборка в `dist/` (`tsc -b && vite build`).
- `npm run preview` - показ production-сборки локальным сервером.

Переменные окружения: 
- `VITE_API_BASE_URL`
- `VITE_BFF_BASE_URL`
Типы задаются в `src/vite-env.d.ts`.

## Тестирование

Все тесты идут в Chromium (Vitest browser mode + Playwright): 
- настоящие стили Mantine и Tailwind,
- layout и медиа-запросы, 
- без jsdom.

Вьюпорт - 390×844, решение mobile-first.

```sh
npx playwright install chromium   # один раз перед первым запуском на машине
npm run test                      # однократно
npm run test:watch                # в режиме наблюдения
```

Тесты запускаются на хосте: в dev-образе нет браузера.

Правила:

- Чистая логика (`model/`, утилиты) - обычные unit-тесты.
- Компоненты - `render` из `vitest-browser-react`, 
- Действия пользователя - `userEvent` из `vitest/browser`. 
- Компоненты Mantine оборачиваются в `MantineProvider`, адрес и навигация даются через `createMemoryRouter` поверх `app/routes.tsx`.
- Сеть не поднимается: модуль `apiClient` заменяется заглушкой через `vi.mock`.

## Перед фиксацией изменений

```sh
npm run typecheck
npm run lint
npm run test
```
