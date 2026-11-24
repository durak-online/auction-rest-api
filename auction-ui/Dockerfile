FROM node:20-alpine AS build
WORKDIR /app
COPY auction-ui/package*.json ./
RUN npm ci
COPY auction-ui/ ./
ARG VITE_API_URL=/api
ARG VITE_SIGNALR_URL=/hubs/auction
ARG VITE_BACKEND_URL=http://webapi:80
ENV VITE_API_URL=$VITE_API_URL
ENV VITE_SIGNALR_URL=$VITE_SIGNALR_URL
RUN npm run build

FROM nginx:alpine
COPY --from=build /app/dist /usr/share/nginx/html
COPY auction-ui/nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]