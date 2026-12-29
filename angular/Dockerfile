# syntax=docker/dockerfile:1
FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json .npmrc ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npx ng build --configuration production

# The API address is not baked in: nginx answers /getEnvConfig from the environment (see
# nginx.conf.template), and ABP merges that into environment.prod.ts at start-up.
FROM nginx:1.27-alpine
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist/CarRadar/browser /usr/share/nginx/html
ENV API_URL=http://localhost:44301 \
    WEB_URL=http://localhost:4200 \
    REQUIRE_HTTPS=false
EXPOSE 80
