module.exports = {
    aliases: {

    },
    clean: [
        "@libs/leaflet",
        "@libs/uplot"
    ],
    mappings: {
        // Flight analysis page (UC-20): map (BSD-2-Clause) and time-series charts (MIT).
        "@node_modules/leaflet/dist/leaflet.js": "@libs/leaflet/",
        "@node_modules/leaflet/dist/leaflet.css": "@libs/leaflet/",
        "@node_modules/leaflet/dist/images/*": "@libs/leaflet/images/",
        "@node_modules/uplot/dist/uPlot.iife.min.js": "@libs/uplot/",
        "@node_modules/uplot/dist/uPlot.min.css": "@libs/uplot/"
    }
};
