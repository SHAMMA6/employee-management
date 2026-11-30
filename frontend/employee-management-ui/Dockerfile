# syntax=docker/dockerfile:1
# Web image (PLAN §11.4): builds the Angular app and serves it with an unprivileged nginx that also proxies the API.
#   docker build frontend/employee-management-ui

FROM node:22-alpine AS build
WORKDIR /app
ENV NG_CLI_ANALYTICS=false
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npm run build

FROM nginxinc/nginx-unprivileged:stable-alpine AS runtime
COPY nginx/default.conf /etc/nginx/conf.d/default.conf
COPY nginx/security-headers.conf /etc/nginx/snippets/security-headers.conf
COPY --from=build /app/dist/employee-management-ui/browser /usr/share/nginx/html
EXPOSE 8080
